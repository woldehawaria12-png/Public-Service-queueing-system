using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BusQueue.Client.Models;
using Microsoft.AspNetCore.Components.Forms;

namespace BusQueue.Client.Services;

public class ApiException : Exception
{
    public int StatusCode { get; }
    public ApiException(int status, string message) : base(message) => StatusCode = status;
}

public class Api
{
    private readonly HttpClient _http;
    private string? _token;
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public Api(HttpClient http) => _http = http;

    public string Origin => _http.BaseAddress?.ToString().TrimEnd('/') ?? "";

    public string RootOrigin
    {
        get
        {
            var o = Origin;
            return o.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? o[..^4] : o;
        }
    }

    public event Action? Unauthorized;

    public void SetToken(string? token)
    {
        _token = token;
        _http.DefaultRequestHeaders.Authorization = token is null
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    private async Task<(bool Ok, string Error, T? Data)> SendAsync<T>(HttpRequestMessage request) where T : class
    {
        try
        {
            var res = await _http.SendAsync(request);
            var body = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode)
            {
                if ((int)res.StatusCode == 401) Unauthorized?.Invoke();
                var msg = TryGetMessage(body) ?? $"Request failed ({(int)res.StatusCode}).";
                return (false, msg, null);
            }
            if (string.IsNullOrWhiteSpace(body)) return (true, "", null);
            var data = JsonSerializer.Deserialize<T>(body, _json);
            return (true, "", data);
        }
        catch (Exception ex)
        {
            return (false, $"Network error: {ex.Message}", null);
        }
    }

    private static string? TryGetMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var m)) return m.ToString();
            if (doc.RootElement.TryGetProperty("error", out var e)) return e.ToString();
        }
        catch { }
        return null;
    }

    private HttpRequestMessage Req(HttpMethod method, string url) => new(method, url);

    // ---------- Auth ----------

    public async Task<(bool Ok, string Error, AuthResponse? Data)> LoginAsync(string phone, string password)
    {
        var req = Req(HttpMethod.Post, "auth/login");
        req.Content = JsonContent.Create(new { phone, password });
        return await SendAsync<AuthResponse>(req);
    }

    public async Task<(bool Ok, string Error, AuthResponse? Data)> RegisterAsync(string fullName, string phone, string password, string organization, string gender, string phoneNumber, IBrowserFile? photo, IBrowserFile? institutionPhoto)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(fullName), "fullName");
        form.Add(new StringContent(phone), "phone");
        form.Add(new StringContent(password), "password");
        if (!string.IsNullOrEmpty(organization)) form.Add(new StringContent(organization), "organization");
        if (!string.IsNullOrEmpty(gender)) form.Add(new StringContent(gender), "gender");
        if (!string.IsNullOrEmpty(phoneNumber)) form.Add(new StringContent(phoneNumber), "phoneNumber");
        if (photo is not null && photo.Size > 0)
        {
            var stream = photo.OpenReadStream(2 * 1024 * 1024);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
            form.Add(content, "photo", photo.Name);
        }
        if (institutionPhoto is not null && institutionPhoto.Size > 0)
        {
            var stream = institutionPhoto.OpenReadStream(2 * 1024 * 1024);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(institutionPhoto.ContentType);
            form.Add(content, "institutionPhoto", institutionPhoto.Name);
        }
        var req = Req(HttpMethod.Post, "auth/register");
        req.Content = form;
        return await SendAsync<AuthResponse>(req);
    }

    public async Task<(bool Ok, string Error, string? PhotoUrl)> UploadPhotoAsync(IBrowserFile photo)
    {
        using var form = new MultipartFormDataContent();
        var stream = photo.OpenReadStream(2 * 1024 * 1024);
        var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
        form.Add(content, "photo", photo.Name);
        var req = Req(HttpMethod.Post, "auth/photo");
        req.Content = form;
        var (ok, err, data) = await SendAsync<PhotoResponse>(req);
        return (ok, err, data?.PhotoUrl);
    }

    public async Task<(bool Ok, string Error, string? PhotoUrl)> UploadInstitutionPhotoAsync(IBrowserFile photo)
    {
        using var form = new MultipartFormDataContent();
        var stream = photo.OpenReadStream(2 * 1024 * 1024);
        var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
        form.Add(content, "photo", photo.Name);
        var req = Req(HttpMethod.Post, "auth/institution-photo");
        req.Content = form;
        var (ok, err, data) = await SendAsync<PhotoResponse>(req);
        return (ok, err, data?.PhotoUrl);
    }

    private class PhotoResponse
    {
        public string? PhotoUrl { get; set; }
    }

    public async Task<(bool Ok, string Error, ProfileResponse? Data)> UpdateProfileAsync(string fullName, string organization, string phone, string gender, string phoneNumber)
    {
        var req = Req(HttpMethod.Patch, "auth/profile");
        req.Content = JsonContent.Create(new { fullName, organization, phone, gender, phoneNumber });
        return await SendAsync<ProfileResponse>(req);
    }

    public async Task<(bool Ok, string Error)> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        var req = Req(HttpMethod.Post, "auth/change-password");
        req.Content = JsonContent.Create(new { currentPassword, newPassword });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error, object? Data)> MeAsync()
    {
        var req = Req(HttpMethod.Get, "auth/me");
        var res = await _http.SendAsync(req);
        if (!res.IsSuccessStatusCode) return (false, "", null);
        var json = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var role = doc.RootElement.TryGetProperty("role", out var r) ? r.GetString() ?? "" : "";
        return (true, "", new { role });
    }

    // ---------- Buses & Queues ----------

    public async Task<List<Bus>> GetBusesAsync()
    {
        var res = await _http.GetFromJsonAsync<List<Bus>>("buses", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, QueueEntry? Data)> CreateQueueAsync(string busId, string passengerId)
    {
        var req = Req(HttpMethod.Post, "queues");
        req.Content = JsonContent.Create(new { busId, passengerId });
        return await SendAsync<QueueEntry>(req);
    }

    public async Task<List<QueueEntry>> GetQueuesAsync(string? busId = null)
    {
        var url = string.IsNullOrEmpty(busId) ? "queues" : $"queues?busId={busId}";
        var res = await _http.GetFromJsonAsync<List<QueueEntry>>(url, _json);
        return res ?? new();
    }

    public async Task<PassengerStats?> GetPassengerStatsAsync(string period, string? busId = null, string? direction = null)
    {
        var q = new List<string> { $"period={period}" };
        if (!string.IsNullOrEmpty(busId)) q.Add($"busId={busId}");
        if (!string.IsNullOrEmpty(direction)) q.Add($"direction={direction}");
        var res = await _http.GetFromJsonAsync<PassengerStats>($"queues/stats?{string.Join("&", q)}", _json);
        return res;
    }

    public async Task<byte[]?> DownloadPassengerStatsAsync(string format, string period, string? busId = null, string? direction = null)
    {
        var q = new List<string> { $"format={format}", $"period={period}" };
        if (!string.IsNullOrEmpty(busId)) q.Add($"busId={busId}");
        if (!string.IsNullOrEmpty(direction)) q.Add($"direction={direction}");
        var res = await _http.GetAsync($"queues/stats/export?{string.Join("&", q)}");
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadAsByteArrayAsync();
    }

    public async Task<RegistrationWindow?> GetRegistrationWindowAsync()
    {
        return await _http.GetFromJsonAsync<RegistrationWindow>("queues/registration-window", _json);
    }

    // ---------- Site Admins ----------

    public async Task<List<SiteAdmin>> GetSiteAdminsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<SiteAdmin>>("site-admins", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> CreateSiteAdminAsync(string fullName, string phone, string password, string? organization, string busId)
    {
        var req = Req(HttpMethod.Post, "site-admins");
        req.Content = JsonContent.Create(new { fullName, phone, password, organization, busId });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> UpdateSiteAdminAsync(string id, string? status = null, string? busId = null, string? password = null)
    {
        var req = Req(HttpMethod.Patch, $"site-admins/{id}");
        req.Content = JsonContent.Create(new { status, busId, password });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<List<SiteAdminPassenger>> GetSiteAdminPassengersAsync(string siteAdminId)
    {
        var res = await _http.GetFromJsonAsync<List<SiteAdminPassenger>>($"site-admins/{siteAdminId}/passengers", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> ReassignPassengerAsync(string siteAdminId, string passengerId, string? targetSiteAdminId)
    {
        var req = Req(HttpMethod.Patch, $"site-admins/{siteAdminId}/passengers/{passengerId}");
        req.Content = JsonContent.Create(new { siteAdminId = targetSiteAdminId });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<Bus?> GetSiteAdminBusAsync()
    {
        var res = await _http.GetFromJsonAsync<Bus>("site-admin/my-bus", _json);
        return res;
    }

    public async Task<List<SiteAdminPassenger>> GetMyPassengersAsync()
    {
        var res = await _http.GetFromJsonAsync<List<SiteAdminPassenger>>("site-admin/passengers", _json);
        return res ?? new();
    }

    public async Task<List<QueueEntry>> GetAllQueuesAsync(string? period = null, string? busId = null)
    {
        var url = "queues/all?";
        if (!string.IsNullOrEmpty(period)) url += $"period={Uri.EscapeDataString(period)}&";
        if (!string.IsNullOrEmpty(busId)) url += $"busId={Uri.EscapeDataString(busId)}&";
        var req = Req(HttpMethod.Get, url);
        var (ok, _, data) = await SendAsync<List<QueueEntry>>(req);
        return ok ? data ?? new() : new();
    }

    public async Task<List<QueueEntry>> GetSiteAdminQueueAsync()
    {
        var res = await _http.GetFromJsonAsync<List<QueueEntry>>("site-admin/queue", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> UpdateSiteAdminQueueStatusAsync(string queueId, string status)
    {
        var req = Req(HttpMethod.Patch, $"site-admin/queue/{queueId}");
        req.Content = JsonContent.Create(new { status });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> RequestBoardAsync(string queueId, string passengerId)
    {
        var req = Req(HttpMethod.Post, $"queues/{queueId}/board");
        req.Content = JsonContent.Create(new { passengerId });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<List<QueueEntry>> GetMyQueuesAsync(string passengerId)
    {
        var res = await _http.GetFromJsonAsync<List<QueueEntry>>($"queues/mine?passengerId={passengerId}", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> CancelQueueAsync(string queueId, string passengerId)
    {
        var req = Req(HttpMethod.Post, $"queues/{queueId}/cancel");
        req.Content = JsonContent.Create(new { passengerId });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> ConfirmBoardAsync(string queueId, string passengerId)
    {
        var req = Req(HttpMethod.Post, $"queues/{queueId}/confirm-board");
        req.Content = JsonContent.Create(new { passengerId });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<BoardingCounts?> GetBoardingCountsAsync(string busId, string? date = null)
    {
        var url = $"queues/boarding-counts?busId={busId}";
        if (!string.IsNullOrEmpty(date)) url += $"&date={date}";
        return await _http.GetFromJsonAsync<BoardingCounts>(url, _json);
    }

    public async Task<(bool Ok, string Error, QueueEntry? Data)> GetQueueAsync(string id)
    {
        var req = Req(HttpMethod.Get, $"queues/{id}");
        return await SendAsync<QueueEntry>(req);
    }

    public async Task<List<QueueEntry>> GetQueueHistoryAsync(string passengerId)
    {
        var res = await _http.GetFromJsonAsync<List<QueueEntry>>($"queues/history?passengerId={passengerId}", _json);
        return res ?? new();
    }

    // ---------- Complaints ----------

    public async Task<List<ComplaintCategory>> GetCategoriesAsync()
    {
        var res = await _http.GetFromJsonAsync<List<ComplaintCategory>>("complaints/categories", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, ComplaintCategory? Data)> CreateCategoryAsync(string name, List<string> subcategories)
    {
        var req = Req(HttpMethod.Post, "complaints/categories");
        req.Content = JsonContent.Create(new { name, subcategories });
        return await SendAsync<ComplaintCategory>(req);
    }

    public async Task<(bool Ok, string Error, Complaint? Data)> SubmitComplaintAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "complaints");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<Complaint>(req);
    }

    public async Task<List<Complaint>> GetMyComplaintsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<Complaint>>("complaints/mine", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, TrackedComplaint? Data)> TrackComplaintAsync(string reference, string pin)
    {
        var req = Req(HttpMethod.Get, $"complaints/track/{Uri.EscapeDataString(reference)}?pin={Uri.EscapeDataString(pin)}");
        return await SendAsync<TrackedComplaint>(req);
    }

    public async Task<(bool Ok, string Error, TrackedComplaint? Data)> TrackByPinAsync(string pin)
    {
        var req = Req(HttpMethod.Get, $"complaints/track-by-pin/{Uri.EscapeDataString(pin)}");
        return await SendAsync<TrackedComplaint>(req);
    }

    public async Task<List<Announcement>> GetAnnouncementsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<Announcement>>("announcements", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> CreateAnnouncementAsync(string title, string message, IBrowserFile? photo = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(title), "title");
        form.Add(new StringContent(message), "message");
        if (photo is not null && photo.Size > 0)
        {
            var stream = photo.OpenReadStream(5 * 1024 * 1024);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
            form.Add(content, "photo", photo.Name);
        }
        var req = Req(HttpMethod.Post, "announcements");
        req.Content = form;
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, bool Liked, int LikeCount)> LikeAnnouncementAsync(string id)
    {
        var req = Req(HttpMethod.Post, $"announcements/{id}/like");
        var (ok, _, data) = await SendAsync<LikeResult>(req);
        if (!ok || data is null) return (false, false, 0);
        return (true, data.Liked, data.LikeCount);
    }

    public async Task<List<AnnouncementComment>> GetAnnouncementCommentsAsync(string id)
    {
        var res = await _http.GetFromJsonAsync<List<AnnouncementComment>>($"announcements/{id}/comments", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> AddAnnouncementCommentAsync(string id, string text)
    {
        var req = Req(HttpMethod.Post, $"announcements/{id}/comments");
        req.Content = JsonContent.Create(new { text });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> DeleteAnnouncementCommentAsync(string commentId)
    {
        var req = Req(HttpMethod.Delete, $"announcements/comments/{commentId}");
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    private class LikeResult
    {
        public bool Liked { get; set; }
        public int LikeCount { get; set; }
    }

    // ---------- Public Bus ID requests ----------

    public async Task<(bool Ok, string Error, string? RequestNumber)> SubmitBusIdRequestAsync(string fullName, string phone, string institution, string reason, IBrowserFile? attachment)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(fullName), "fullName");
        form.Add(new StringContent(phone), "phone");
        form.Add(new StringContent(institution), "institution");
        if (!string.IsNullOrEmpty(reason)) form.Add(new StringContent(reason), "reason");
        if (attachment is not null && attachment.Size > 0)
        {
            var stream = attachment.OpenReadStream(5 * 1024 * 1024);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(attachment.ContentType);
            form.Add(content, "attachment", attachment.Name);
        }
        var req = Req(HttpMethod.Post, "public-bus-id-requests");
        req.Content = form;
        var (ok, err, data) = await SendAsync<BusIdSubmitResult>(req);
        return (ok, err, data?.RequestNumber);
    }

    public async Task<PublicBusIdRequest?> GetBusIdRequestByNumberAsync(string requestNumber)
    {
        try
        {
            return await _http.GetFromJsonAsync<PublicBusIdRequest>($"public-bus-id-requests/track?requestNumber={Uri.EscapeDataString(requestNumber)}", _json);
        }
        catch { return null; }
    }

    public async Task<PublicBusIdRequest?> GetMyBusIdRequestAsync(string phone)
    {
        try
        {
            return await _http.GetFromJsonAsync<PublicBusIdRequest>($"public-bus-id-requests/mine?phone={Uri.EscapeDataString(phone)}", _json);
        }
        catch { return null; }
    }

    public async Task<List<PublicBusIdRequest>> GetPendingBusIdRequestsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<PublicBusIdRequest>>("public-bus-id-requests/pending-org-head", _json);
        return res ?? new();
    }

    public async Task<List<PublicBusIdRequest>> GetAllBusIdRequestsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<PublicBusIdRequest>>("public-bus-id-requests/all", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error)> ApproveBusIdRequestAsync(string id)
    {
        var req = Req(HttpMethod.Post, $"public-bus-id-requests/{id}/approve");
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> RejectBusIdRequestAsync(string id)
    {
        var req = Req(HttpMethod.Post, $"public-bus-id-requests/{id}/reject");
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> SetBusIdAppointmentAsync(string id, DateTime date, string time, string location)
    {
        var req = Req(HttpMethod.Post, $"public-bus-id-requests/{id}/appointment");
        req.Content = JsonContent.Create(new { appointmentDate = date, appointmentTime = time, appointmentLocation = location });
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> CompleteBusIdRequestAsync(string id)
    {
        var req = Req(HttpMethod.Post, $"public-bus-id-requests/{id}/complete");
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    private class BusIdSubmitResult
    {
        public string? RequestNumber { get; set; }
    }

    public async Task<ComplaintSummary?> GetComplaintSummaryAsync()
    {
        return await _http.GetFromJsonAsync<ComplaintSummary>("complaints/summary", _json);
    }

    public async Task<List<Complaint>> GetComplaintsAsync(string? status = null, string? categoryId = null, string? busId = null)
    {
        var q = new List<string>();
        if (!string.IsNullOrEmpty(status)) q.Add($"status={status}");
        if (!string.IsNullOrEmpty(categoryId)) q.Add($"categoryId={categoryId}");
        if (!string.IsNullOrEmpty(busId)) q.Add($"busId={busId}");
        var url = "complaints" + (q.Count > 0 ? "?" + string.Join("&", q) : "");
        var res = await _http.GetFromJsonAsync<List<Complaint>>(url, _json);
        return res ?? new();
    }

    public async Task<Complaint?> GetComplaintAsync(string id)
    {
        return await _http.GetFromJsonAsync<Complaint>($"complaints/{id}", _json);
    }

    public async Task<(bool Ok, string Error, Complaint? Data)> UpdateComplaintStatusAsync(string id, string status, string? note, string? resolution)
    {
        var req = Req(HttpMethod.Patch, $"complaints/{id}/status");
        req.Content = JsonContent.Create(new { status, note, resolution });
        return await SendAsync<Complaint>(req);
    }

    public async Task<(bool Ok, string Error, Complaint? Data)> AssignComplaintAsync(string id, string assigneeId, string? reason)
    {
        var req = Req(HttpMethod.Post, $"complaints/{id}/assign");
        req.Content = JsonContent.Create(new { assigneeId, reason });
        return await SendAsync<Complaint>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> DriverResponseAsync(string id, string explanation)
    {
        var req = Req(HttpMethod.Post, $"complaints/{id}/driver-response");
        req.Content = JsonContent.Create(new { explanation });
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> SaveInvestigationAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Post, $"complaints/{id}/investigation");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> SubmitFeedbackAsync(string id, int rating, string? comment)
    {
        var req = Req(HttpMethod.Post, $"complaints/{id}/feedback");
        req.Content = JsonContent.Create(new { rating, comment });
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, ComplaintAttachment? Data)> UploadAttachmentAsync(string complaintId, IBrowserFile file)
    {
        using var form = new MultipartFormDataContent();
        var stream = file.OpenReadStream(10 * 1024 * 1024);
        var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
        form.Add(content, "file", file.Name);
        var req = Req(HttpMethod.Post, $"complaints/{complaintId}/attachments");
        req.Content = form;
        return await SendAsync<ComplaintAttachment>(req);
    }

    public async Task<(bool Ok, byte[]? Data, string? FileName, string Error)> ExportReportAsync(string format, string? from, string? to)
    {
        var url = $"complaints/reports/export?format={format}";
        if (!string.IsNullOrEmpty(from)) url += $"&from={Uri.EscapeDataString(from)}";
        if (!string.IsNullOrEmpty(to)) url += $"&to={Uri.EscapeDataString(to)}";
        try
        {
            var res = await _http.GetAsync(url);
            if (!res.IsSuccessStatusCode) return (false, null, null, $"Export failed ({(int)res.StatusCode}).");
            var bytes = await res.Content.ReadAsByteArrayAsync();
            var name = res.Content.Headers.ContentDisposition?.FileNameStar ?? res.Content.Headers.ContentDisposition?.FileName ?? $"complaints.{format}";
            return (true, bytes, name.Trim('"'), "");
        }
        catch (Exception ex) { return (false, null, null, ex.Message); }
    }

    // ---------- Push notifications ----------

    public async Task<string?> GetVapidKeyAsync()
    {
        try
        {
            var res = await _http.GetFromJsonAsync<VapidKeyResponse>("push/vapid-key", _json);
            return res?.PublicKey;
        }
        catch { return null; }
    }

    public async Task<(bool Ok, string Error)> SubscribePushAsync(object subscription)
    {
        var req = Req(HttpMethod.Post, "push/subscribe");
        req.Content = JsonContent.Create(subscription);
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    public async Task<(bool Ok, string Error)> TestPushAsync()
    {
        var req = Req(HttpMethod.Post, "push/test");
        var (ok, err, _) = await SendAsync<object>(req);
        return (ok, err);
    }

    private class VapidKeyResponse
    {
        public string? PublicKey { get; set; }
    }

    // ---------- Notifications ----------

    public async Task<List<AppNotification>> GetNotificationsAsync()
    {
        var res = await _http.GetFromJsonAsync<List<AppNotification>>("notifications", _json);
        return res ?? new();
    }

    public async Task<int> GetUnreadCountAsync()
    {
        var res = await _http.GetAsync("notifications/unread-count");
        if (!res.IsSuccessStatusCode) return 0;
        var body = await res.Content.ReadAsStringAsync();
        return int.TryParse(body, out var n) ? n : 0;
    }

    public async Task MarkNotificationReadAsync(string id)
    {
        await _http.PostAsync($"notifications/{id}/read", null);
    }

    public async Task MarkAllNotificationsReadAsync()
    {
        await _http.PostAsync("notifications/read-all", null);
    }

    // ---------- Supervisor ----------

    public async Task<List<QueueEntry>> GetSiteAdminQueuesAsync(string busId, string? date = null)
    {
        var url = $"supervisor/queues?busId={busId}" + (string.IsNullOrEmpty(date) ? "" : $"&date={date}");
        var res = await _http.GetFromJsonAsync<List<QueueEntry>>(url, _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, QueueEntry? Data)> UpdateQueueStatusAsync(string id, string status)
    {
        var req = Req(HttpMethod.Patch, $"supervisor/queues/{id}");
        req.Content = JsonContent.Create(new { status });
        return await SendAsync<QueueEntry>(req);
    }

    public async Task<QueueReport?> GetReportAsync(string period, string? busId = null)
    {
        var url = $"supervisor/reports?period={period}" + (string.IsNullOrEmpty(busId) ? "" : $"&busId={busId}");
        return await _http.GetFromJsonAsync<QueueReport>(url, _json);
    }

    // ---------- Admin ----------

    public async Task<List<StaffUser>> GetAdminUsersAsync(string? role = null)
    {
        var url = string.IsNullOrEmpty(role) ? "admin/users" : $"admin/users?role={role}";
        var res = await _http.GetFromJsonAsync<List<StaffUser>>(url, _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, object? Data)> CreateStaffAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "admin/users");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> ResetPasswordAsync(string userId, string newPassword)
    {
        var req = Req(HttpMethod.Post, "admin/users/reset-password");
        req.Content = JsonContent.Create(new { userId, newPassword });
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> SetUserStatusAsync(string userId, string status)
    {
        var req = Req(HttpMethod.Patch, $"admin/users/{userId}/status");
        req.Content = JsonContent.Create(new { status });
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> DeleteUserAsync(string userId)
    {
        var req = Req(HttpMethod.Delete, $"admin/users/{userId}");
        return await SendAsync<object>(req);
    }

    public async Task<(bool Ok, string Error, object? Data)> UpdateUserAsync(string userId, object payload)
    {
        var req = Req(HttpMethod.Patch, $"admin/users/{userId}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<object>(req);
    }

    // ---------- ORG_HEAD bus management ----------

    public async Task<List<Bus>> GetOrgHeadBusesAsync()
    {
        var res = await _http.GetFromJsonAsync<List<Bus>>("orghead/buses", _json);
        return res ?? new();
    }

    public async Task<List<OrgHeadDriver>> GetOrgHeadDriversAsync()
    {
        var res = await _http.GetFromJsonAsync<List<OrgHeadDriver>>("orghead/buses/drivers", _json);
        return res ?? new();
    }

    public async Task<(bool Ok, string Error, Bus? Data)> CreateOrgHeadBusAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "orghead/buses");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<Bus>(req);
    }

    public async Task<(bool Ok, string Error, Bus? Data)> UpdateOrgHeadBusAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Patch, $"orghead/buses/{id}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<Bus>(req);
    }

    // ---------- Public Service Reports ----------

    public async Task<(bool Ok, string Error, PublicServiceReport? Data)> SubmitReportAsync(
        string reportType, string fullName, string phoneNumber, string? publicBusId,
        string institutionName, string? location, string description, IBrowserFile? attachment)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(reportType), "reportType");
        form.Add(new StringContent(fullName), "fullName");
        form.Add(new StringContent(phoneNumber), "phoneNumber");
        if (!string.IsNullOrEmpty(publicBusId)) form.Add(new StringContent(publicBusId), "publicBusId");
        form.Add(new StringContent(institutionName), "institutionName");
        if (!string.IsNullOrEmpty(location)) form.Add(new StringContent(location), "location");
        form.Add(new StringContent(description), "description");
        if (attachment is not null && attachment.Size > 0)
        {
            var stream = attachment.OpenReadStream(10 * 1024 * 1024);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(attachment.ContentType);
            form.Add(content, "attachment", attachment.Name);
        }
        var req = Req(HttpMethod.Post, "reports");
        req.Content = form;
        return await SendAsync<PublicServiceReport>(req);
    }

    public async Task<List<PublicServiceReport>> GetMyReportsAsync()
    {
        var req = Req(HttpMethod.Get, "reports/mine");
        var (ok, _, data) = await SendAsync<List<PublicServiceReport>>(req);
        return ok && data is not null ? data : new List<PublicServiceReport>();
    }

    public async Task<(bool Ok, string Error, PublicServiceReport? Data)> TrackReportAsync(string reportNumber, string phone)
    {
        var req = Req(HttpMethod.Get, $"reports/track?reportNumber={Uri.EscapeDataString(reportNumber)}&phone={Uri.EscapeDataString(phone)}");
        return await SendAsync<PublicServiceReport>(req);
    }

    public async Task<List<PublicServiceReport>> GetReportsAsync(string? q = null, string? reportType = null, string? status = null)
    {
        var url = "reports?";
        if (!string.IsNullOrEmpty(q)) url += $"q={Uri.EscapeDataString(q)}&";
        if (!string.IsNullOrEmpty(reportType)) url += $"reportType={Uri.EscapeDataString(reportType)}&";
        if (!string.IsNullOrEmpty(status)) url += $"status={Uri.EscapeDataString(status)}&";
        var req = Req(HttpMethod.Get, url);
        var (ok, _, data) = await SendAsync<List<PublicServiceReport>>(req);
        return ok && data is not null ? data : new List<PublicServiceReport>();
    }

    public async Task<(bool Ok, string Error, PublicServiceReport? Data)> GetReportAsync(string id)
    {
        var req = Req(HttpMethod.Get, $"reports/{id}");
        return await SendAsync<PublicServiceReport>(req);
    }

    public async Task<(bool Ok, string Error, PublicServiceReport? Data)> UpdateReportAsync(string id, string? status, string? investigationNote, string? resolution, DateTime? appointmentDate = null, string? appointmentTime = null, string? appointmentLocation = null)
    {
        var req = Req(HttpMethod.Patch, $"reports/{id}");
        req.Content = JsonContent.Create(new { status, investigationNote, resolution, appointmentDate, appointmentTime, appointmentLocation });
        return await SendAsync<PublicServiceReport>(req);
    }

    // ---------- Transport Management ----------

    public async Task<TransportDashboard?> GetTransportDashboardAsync()
    {
        var req = Req(HttpMethod.Get, "transport/dashboard");
        var (ok, _, data) = await SendAsync<TransportDashboard>(req);
        return ok ? data : null;
    }

    public async Task<List<TransportDriver>> GetTransportDriversAsync(string? search = null, string? status = null)
    {
        var url = "transport/drivers?";
        if (!string.IsNullOrEmpty(search)) url += $"search={Uri.EscapeDataString(search)}&";
        if (!string.IsNullOrEmpty(status)) url += $"status={Uri.EscapeDataString(status)}&";
        var req = Req(HttpMethod.Get, url);
        var (ok, _, data) = await SendAsync<List<TransportDriver>>(req);
        return ok && data is not null ? data : new List<TransportDriver>();
    }

    public async Task<(bool Ok, string Error, TransportDriver? Data)> CreateTransportDriverAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "transport/drivers");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportDriver>(req);
    }

    public async Task<(bool Ok, string Error, TransportDriver? Data)> UpdateTransportDriverAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Patch, $"transport/drivers/{id}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportDriver>(req);
    }

    public async Task<List<Bus>> GetTransportBusesAsync()
    {
        var req = Req(HttpMethod.Get, "transport/buses");
        var (ok, _, data) = await SendAsync<List<Bus>>(req);
        return ok && data is not null ? data : new List<Bus>();
    }

    public async Task<(bool Ok, string Error, Bus? Data)> CreateTransportBusAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "transport/buses");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<Bus>(req);
    }

    public async Task<(bool Ok, string Error, Bus? Data)> UpdateTransportBusAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Patch, $"transport/buses/{id}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<Bus>(req);
    }

    public async Task<List<TransportAccident>> GetTransportAccidentsAsync(string? status = null)
    {
        var url = "transport/accidents" + (string.IsNullOrEmpty(status) ? "" : $"?status={Uri.EscapeDataString(status)}");
        var req = Req(HttpMethod.Get, url);
        var (ok, _, data) = await SendAsync<List<TransportAccident>>(req);
        return ok && data is not null ? data : new List<TransportAccident>();
    }

    public async Task<(bool Ok, string Error, TransportAccident? Data)> CreateTransportAccidentAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "transport/accidents");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportAccident>(req);
    }

    public async Task<(bool Ok, string Error, TransportAccident? Data)> UpdateTransportAccidentAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Patch, $"transport/accidents/{id}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportAccident>(req);
    }

    public async Task<List<TransportDeployment>> GetTransportDeploymentsAsync(string? date = null, string? status = null)
    {
        var url = "transport/deployments?";
        if (!string.IsNullOrEmpty(date)) url += $"date={Uri.EscapeDataString(date)}&";
        if (!string.IsNullOrEmpty(status)) url += $"status={Uri.EscapeDataString(status)}&";
        var req = Req(HttpMethod.Get, url);
        var (ok, _, data) = await SendAsync<List<TransportDeployment>>(req);
        return ok && data is not null ? data : new List<TransportDeployment>();
    }

    public async Task<(bool Ok, string Error, TransportDeployment? Data)> CreateTransportDeploymentAsync(object payload)
    {
        var req = Req(HttpMethod.Post, "transport/deployments");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportDeployment>(req);
    }

    public async Task<(bool Ok, string Error, TransportDeployment? Data)> UpdateTransportDeploymentAsync(string id, object payload)
    {
        var req = Req(HttpMethod.Patch, $"transport/deployments/{id}");
        req.Content = JsonContent.Create(payload);
        return await SendAsync<TransportDeployment>(req);
    }
}
