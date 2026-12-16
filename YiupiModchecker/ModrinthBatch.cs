using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YiupiModchecker;

internal static class ModrinthBatch
{
	// A null response means unavailable. An empty map is a successful lookup.
	public static async Task<Dictionary<string, string>?> Lookup(
		HttpClient client, string[] hashes, CancellationToken token)
	{
		var matches = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var projects = new Dictionary<string, string>();
		if (hashes.Length == 0) return matches;
		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromSeconds(12));
			var ct = timeout.Token;
			using var response = await client.PostAsJsonAsync("https://api.modrinth.com/v2/version_files",
				new { hashes, algorithm = "sha1" }, ct);
			if (!response.IsSuccessStatusCode) return null;
			using var data = await response.Content.ReadFromJsonAsync<JsonDocument>(ct);
			foreach (var pair in data.RootElement.EnumerateObject())
			{
				var version = pair.Value;
				matches[pair.Name] = version.TryGetProperty("name", out var name) ? name.GetString() ?? "Modrinth" : "Modrinth";
				if (version.TryGetProperty("project_id", out var id) && id.GetString() is string pid)
					projects[pair.Name] = pid;
			}
		}
		catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
		{
			token.ThrowIfCancellationRequested();
			return null;
		}

		// Project titles are optional. Keep matched version names on failure.
		if (projects.Count == 0) return matches;
		try
		{
			var ids = Uri.EscapeDataString(JsonSerializer.Serialize(projects.Values.Distinct()));
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromSeconds(5));
			using var data = await client.GetFromJsonAsync<JsonDocument>(
				"https://api.modrinth.com/v2/projects?ids=" + ids, timeout.Token);
			var names = new Dictionary<string, string>();
			foreach (var project in data.RootElement.EnumerateArray())
				if (project.TryGetProperty("id", out var id) && project.TryGetProperty("title", out var title)
					&& id.GetString() is string key && title.GetString() is string value) names[key] = value;
			foreach (var (hash, id) in projects)
				if (names.TryGetValue(id, out var title)) matches[hash] = title;
		}
		catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
		{
			token.ThrowIfCancellationRequested();
		}
		return matches;
	}

	public static async Task<(bool Available, string? Title)> Megabase(HttpClient client, string hash, CancellationToken token)
	{
		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromSeconds(6));
			using var response = await client.GetAsync("https://megabase.vercel.app/api/query?hash=" + hash, timeout.Token);
			if (response.StatusCode == HttpStatusCode.NotFound) return (true, null);
			if (!response.IsSuccessStatusCode) return (false, null);
			using var doc = await response.Content.ReadFromJsonAsync<JsonDocument>(timeout.Token);
			if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
				&& data.TryGetProperty("name", out var name) && !string.IsNullOrWhiteSpace(name.GetString()))
				return (true, name.GetString());
			return (!doc.RootElement.TryGetProperty("error", out _), null);
		}
		catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
		{
			token.ThrowIfCancellationRequested();
			return (false, null);
		}
	}
}
