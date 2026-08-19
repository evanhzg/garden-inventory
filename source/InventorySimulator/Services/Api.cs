/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace InventorySimulator;

public class Api
{
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    private const int MaxRetries = 3;

    private const int RetryDelayMs = 100;

    public static string GetUrl(string pathname = "")
    {
        // Garden fix: cfg parsing can leak literal quotes into the convar value,
        // producing an invalid URI. Strip quotes/whitespace and any trailing slash.
        var baseUrl = ConVars.Url.Value.Trim().Trim('"', '\'').TrimEnd('/');
        return $"{baseUrl}{pathname}";
    }

    /// <summary>
    /// Returns the trimmed API key, stripping surrounding quotes and whitespace
    /// that CS2's cfg parser can leak into FakeConVar string values.
    /// </summary>
    public static string GetApiKey()
    {
        return ConVars.ApiKey.Value.Trim().Trim('"', '\'');
    }

    public static bool HasApiKey()
    {
        return GetApiKey() != "";
    }

    private static async Task<HttpResponseMessage?> SendPostAsync(string url, object request)
    {
        try
        {
            var content = JsonContent.Create(request);
            var response = await _httpClient.PostAsync(url, content);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                var key = GetApiKey();
                var preview = key.Length >= 4 ? key[..4] + "..." : "(empty)";
                CSS.Plugin.Logger.LogError(
                    "POST {Url} returned 401 – key sent: {Preview} (len={Len}). "
                    + "Make sure invsim_apikey matches INVSIM_API_KEY on Vercel exactly.",
                    url, preview, key.Length
                );
            }
            if (!response.IsSuccessStatusCode)
            {
                CSS.Plugin.Logger.LogError(
                    "POST {Url} failed with status code: {StatusCode}",
                    url,
                    response.StatusCode
                );
            }
            return response;
        }
        catch (Exception error)
        {
            CSS.Plugin.Logger.LogError("POST {Url} failed: {Message}", url, error.Message);
            return null;
        }
    }

    private static async Task PostAsync(string url, object request)
    {
        await SendPostAsync(url, request);
    }

    private static async Task<T?> PostAsync<T>(string url, object request)
        where T : class
    {
        var response = await SendPostAsync(url, request);
        if (response == null)
            return null;
        var responseContent = await response.Content.ReadAsStringAsync();
        return string.IsNullOrEmpty(responseContent)
            ? null
            : JsonSerializer.Deserialize<T>(responseContent);
    }

    public static async Task<EquippedV4Response?> FetchEquippedAsync(ulong steamId)
    {
        var url = GetUrl($"/api/equipped/v4/{steamId}.json");
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
            try
            {
                var response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                var jsonContent = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<EquippedV4Response>(jsonContent);
            }
            catch (Exception error)
            {
                CSS.Plugin.Logger.LogError(
                    "GET {Url} failed (attempt {Attempt}/{MaxRetries}): {Message}",
                    url,
                    attempt,
                    MaxRetries,
                    error.Message
                );
                if (attempt == MaxRetries)
                    return null;
                await Task.Delay(TimeSpan.FromMilliseconds(RetryDelayMs * attempt));
            }
        return null;
    }

    public static async Task SendStatTrakIncrementAsync(ulong userId, int targetUid)
    {
        if (!HasApiKey())
            return;
        var url = GetUrl("/api/increment-item-stattrak");
        var request = new StatTrakIncrementRequest
        {
            ApiKey = GetApiKey(),
            TargetUid = targetUid,
            UserId = userId.ToString(),
        };
        await PostAsync(url, request);
    }

    public static async void SendStatTrakIncrement(ulong userId, int targetUid)
    {
        await SendStatTrakIncrementAsync(userId, targetUid);
    }

    public static async Task<SignInUserResponse?> SendSignIn(string userId)
    {
        var url = GetUrl("/api/sign-in");
        var request = new SignInRequest { ApiKey = GetApiKey(), UserId = userId };
        return await PostAsync<SignInUserResponse>(url, request);
    }

    /// <summary>
    /// Garden fork (R9): fetches the player's loadout names + active flag.
    /// </summary>
    public static async Task<LoadoutsResponse?> FetchLoadoutsAsync(ulong steamId)
    {
        var url = GetUrl($"/api/loadouts/{steamId}.json");
        try
        {
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var jsonContent = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<LoadoutsResponse>(jsonContent);
        }
        catch (Exception error)
        {
            CSS.Plugin.Logger.LogError("GET {Url} failed: {Message}", url, error.Message);
            return null;
        }
    }

    /// <summary>
    /// Garden fork: asks the website to switch the player's active loadout by name.
    /// </summary>
    public static async Task<SelectLoadoutResponse?> SendSelectLoadoutAsync(
        ulong steamId,
        string loadoutName
    )
    {
        var url = GetUrl("/api/select-loadout");
        var key = GetApiKey();
        CSS.Plugin.Logger.LogInformation(
            "select-loadout: sending key preview={Preview} len={Len}",
            key.Length >= 4 ? key[..4] + "..." : "(empty)", key.Length
        );
        var request = new SelectLoadoutRequest
        {
            ApiKey = key,
            UserId = steamId.ToString(),
            LoadoutName = loadoutName,
        };
        return await PostAsync<SelectLoadoutResponse>(url, request);
    }

    // Garden fork: !borrow <key> — import a shared loadout by its short key and
    // make it active (the website merges it into the player's inventory).
    public static async Task<SelectLoadoutResponse?> SendBorrowAsync(ulong steamId, string key)
    {
        var url = GetUrl("/api/loadout/borrow");
        var request = new BorrowRequest
        {
            ApiKey = GetApiKey(),
            UserId = steamId.ToString(),
            Key = key,
        };
        return await PostAsync<SelectLoadoutResponse>(url, request);
    }
}
