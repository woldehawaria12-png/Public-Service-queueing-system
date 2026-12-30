using System.Text.Json;
using BusQueue.Client.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace BusQueue.Client.Services;

public class Session
{
    public AuthUser User { get; set; } = new();
    public string Token { get; set; } = "";
}

public class AuthState
{
    private const string StorageKey = "busqueue_auth";
    private readonly IJSRuntime _js;
    private readonly Api _api;

    public Session? Current { get; private set; }
    public event Action? Changed;

    public AuthState(IJSRuntime js, Api api)
    {
        _js = js;
        _api = api;
        _api.Unauthorized += () => _ = LogoutAsync();
    }

    public bool IsAuthenticated => Current is not null;
    public string Role => Current?.User.Role ?? "";

    public bool HasRole(params string[] roles) => roles.Contains(Role) || Role == "SUPER_ADMIN";

    public async Task InitializeAsync()
    {
        // sessionStorage survives refresh but is cleared when the app/tab closes.
        try { await _js.InvokeVoidAsync("localStorage.removeItem", StorageKey); } catch { }
        try
        {
            var json = await _js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
            if (!string.IsNullOrEmpty(json))
            {
                Current = JsonSerializer.Deserialize<Session>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (Current is not null)
                {
                    _api.SetToken(Current.Token);
                    Changed?.Invoke();
                }
            }
        }
        catch { /* corrupted storage */ }
    }

    public async Task<(bool Ok, string Error)> LoginAsync(string phone, string password)
    {
        var (ok, error, response) = await _api.LoginAsync(phone, password);
        if (!ok || response is null) return (false, error);
        await SetSessionAsync(response);
        return (true, "");
    }

    public async Task<(bool Ok, string Error)> RegisterAsync(string fullName, string phone, string password, string organization, string gender, string phoneNumber, IBrowserFile? photo, IBrowserFile? institutionPhoto)
    {
        var (ok, error, response) = await _api.RegisterAsync(fullName, phone, password, organization, gender, phoneNumber, photo, institutionPhoto);
        if (!ok || response is null) return (false, error);
        await SetSessionAsync(response);
        return (true, "");
    }

    private async Task SetSessionAsync(AuthResponse response)
    {
        Current = new Session { User = response.User, Token = response.Token };
        _api.SetToken(response.Token);
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await _js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, json);
        Changed?.Invoke();
    }

    public async Task<(bool Ok, string Error)> UpdatePhotoAsync(IBrowserFile photo)
    {
        if (Current is null) return (false, "Not logged in.");
        var (ok, err, url) = await _api.UploadPhotoAsync(photo);
        if (!ok || url is null) return (false, err);
        Current.User.PhotoUrl = url;
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await _js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, json);
        Changed?.Invoke();
        return (true, "");
    }

    public async Task<(bool Ok, string Error)> UpdateInstitutionPhotoAsync(IBrowserFile photo)
    {
        if (Current is null) return (false, "Not logged in.");
        var (ok, err, url) = await _api.UploadInstitutionPhotoAsync(photo);
        if (!ok || url is null) return (false, err);
        Current.User.InstitutionPhotoUrl = url;
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await _js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, json);
        Changed?.Invoke();
        return (true, "");
    }

    public async Task<(bool Ok, string Error)> UpdateProfileAsync(string fullName, string organization, string phone, string gender, string phoneNumber)
    {
        if (Current is null) return (false, "Not logged in.");
        var (ok, err, data) = await _api.UpdateProfileAsync(fullName, organization, phone, gender, phoneNumber);
        if (!ok || data?.User is null) return (false, err);
        Current.User.FullName = data.User.FullName;
        Current.User.Phone = data.User.Phone;
        Current.User.Organization = data.User.Organization;
        Current.User.Gender = data.User.Gender;
        Current.User.PhoneNumber = data.User.PhoneNumber;
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await _js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, json);
        Changed?.Invoke();
        return (true, "");
    }

    public async Task LogoutAsync()
    {
        Current = null;
        _api.SetToken(null);
        try { await _js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey); } catch { }
        Changed?.Invoke();
    }
}
