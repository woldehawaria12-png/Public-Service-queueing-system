using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using BusQueue.Client;
using BusQueue.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:4000/api";

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBase.TrimEnd('/') + "/") });
builder.Services.AddScoped<Api>();
builder.Services.AddScoped<AuthState>();

await builder.Build().RunAsync();
