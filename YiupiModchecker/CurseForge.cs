using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace YiupiModchecker;

internal static class CurseForge
{
	private const int MinecraftGameId = 432;

	public static Func<string> AppDataDirProvider = () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "R-check");

	private static string? _key;

	public static HttpClient Client = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(30.0)
	};

	private static string KeyPath => Path.Combine(AppDataDirProvider(), "curseforge.key");

	public static string? ApiKey
	{
		get
		{
			if (_key != null)
			{
				if (_key.Length != 0)
				{
					return _key;
				}
				return null;
			}
			try
			{
				_key = (File.Exists(KeyPath) ? File.ReadAllText(KeyPath).Trim() : "");
			}
			catch
			{
				_key = "";
			}
			if (_key.Length != 0)
			{
				return _key;
			}
			return null;
		}
	}

	public static bool HasKey => ApiKey != null;

	public static void SaveKey(string key)
	{
		try
		{
			Directory.CreateDirectory(AppDataDirProvider());
			File.WriteAllText(KeyPath, (key ?? "").Trim());
			_key = (key ?? "").Trim();
		}
		catch
		{
		}
	}

	public static long Fingerprint(string path)
	{
		try
		{
			byte[] array = File.ReadAllBytes(path);
			int length = 0;
			foreach (byte b in array)
			{
				if (b != 9 && b != 10 && b != 13 && b != 32)
				{
					array[length++] = b;
				}
			}
			return Murmur2(array, length, 1u);
		}
		catch
		{
			return 0L;
		}
	}

	private static long Murmur2(byte[] data, int length, uint seed)
	{
		uint num = seed ^ (uint)length;
		int i;
		for (i = 0; length - i >= 4; i += 4)
		{
			uint num2 = (uint)(data[i] | (data[i + 1] << 8) | (data[i + 2] << 16) | (data[i + 3] << 24));
			num2 *= 1540483477;
			num2 ^= num2 >> 24;
			num2 *= 1540483477;
			num *= 1540483477;
			num ^= num2;
		}
		switch (length - i)
		{
		case 3:
			num ^= (uint)(data[i + 2] << 16);
			goto case 2;
		case 2:
			num ^= (uint)(data[i + 1] << 8);
			goto case 1;
		case 1:
			num ^= data[i];
			num *= 1540483477;
			break;
		}
		num ^= num >> 13;
		num *= 1540483477;
		num ^= num >> 15;
		return num;
	}

	public static async Task<Dictionary<string, string>> MatchAsync(IReadOnlyList<string> paths)
	{
		Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (!HasKey || paths.Count == 0)
		{
			return result;
		}
		Dictionary<long, List<string>> byPrint = new Dictionary<long, List<string>>();
		foreach (string path in paths)
		{
			long num = Fingerprint(path);
			if (num != 0L)
			{
				if (!byPrint.TryGetValue(num, out List<string> value))
				{
					value = (byPrint[num] = new List<string>());
				}
				value.Add(path);
			}
		}
		if (byPrint.Count == 0)
		{
			return result;
		}
		List<long> prints = new List<long>(byPrint.Keys);
		for (int off = 0; off < prints.Count; off += 1000)
		{
			Dictionary<long, int> matches = await QueryFingerprints(prints.GetRange(off, Math.Min(1000, prints.Count - off))).ConfigureAwait(continueOnCapturedContext: false);
			if (matches.Count == 0)
			{
				continue;
			}
			Dictionary<int, string> dictionary = await QueryModNames(new List<int>(matches.Values)).ConfigureAwait(continueOnCapturedContext: false);
			foreach (KeyValuePair<long, int> item in matches)
			{
				if (!byPrint.TryGetValue(item.Key, out List<string> value2))
				{
					continue;
				}
				string value4;
				string value3 = (dictionary.TryGetValue(item.Value, out value4) ? value4 : "CurseForge mod");
				foreach (string item2 in value2)
				{
					result[item2] = value3;
				}
			}
		}
		return result;
	}

	private static async Task<Dictionary<long, int>> QueryFingerprints(List<long> prints)
	{
		Dictionary<long, int> res = new Dictionary<long, int>();
		try
		{
			StringBuilder stringBuilder = new StringBuilder("{\"fingerprints\":[");
			for (int i = 0; i < prints.Count; i++)
			{
				if (i > 0)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(prints[i]);
			}
			stringBuilder.Append("]}");
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://api.curseforge.com/v1/fingerprints");
			req.Headers.TryAddWithoutValidation("x-api-key", ApiKey);
			req.Headers.TryAddWithoutValidation("Accept", "application/json");
			req.Content = new StringContent(stringBuilder.ToString(), Encoding.UTF8, "application/json");
			using HttpResponseMessage resp = await Client.SendAsync(req).ConfigureAwait(continueOnCapturedContext: false);
			if (!resp.IsSuccessStatusCode)
			{
				return res;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			if (!jsonDocument.RootElement.TryGetProperty("data", out var value))
			{
				return res;
			}
			if (!value.TryGetProperty("exactMatches", out var value2) || value2.ValueKind != JsonValueKind.Array)
			{
				return res;
			}
			foreach (JsonElement item in value2.EnumerateArray())
			{
				if (item.TryGetProperty("file", out var value3))
				{
					JsonElement value4;
					long value5;
					long num = ((value3.TryGetProperty("fileFingerprint", out value4) && value4.TryGetInt64(out value5)) ? value5 : 0);
					JsonElement value6;
					int value7;
					int num2 = ((value3.TryGetProperty("modId", out value6) && value6.TryGetInt32(out value7)) ? value7 : 0);
					if (num != 0L && num2 != 0)
					{
						res[num] = num2;
					}
				}
			}
		}
		catch
		{
		}
		return res;
	}

	private static async Task<Dictionary<int, string>> QueryModNames(List<int> modIds)
	{
		Dictionary<int, string> res = new Dictionary<int, string>();
		if (modIds.Count == 0)
		{
			return res;
		}
		try
		{
			HashSet<int> hashSet = new HashSet<int>(modIds);
			StringBuilder stringBuilder = new StringBuilder("{\"modIds\":[");
			bool flag = true;
			foreach (int item in hashSet)
			{
				if (!flag)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(item);
				flag = false;
			}
			stringBuilder.Append("]}");
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://api.curseforge.com/v1/mods");
			req.Headers.TryAddWithoutValidation("x-api-key", ApiKey);
			req.Headers.TryAddWithoutValidation("Accept", "application/json");
			req.Content = new StringContent(stringBuilder.ToString(), Encoding.UTF8, "application/json");
			using HttpResponseMessage resp = await Client.SendAsync(req).ConfigureAwait(continueOnCapturedContext: false);
			if (!resp.IsSuccessStatusCode)
			{
				return res;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			if (!jsonDocument.RootElement.TryGetProperty("data", out var value) || value.ValueKind != JsonValueKind.Array)
			{
				return res;
			}
			foreach (JsonElement item2 in value.EnumerateArray())
			{
				JsonElement value2;
				int value3;
				int num = ((item2.TryGetProperty("id", out value2) && value2.TryGetInt32(out value3)) ? value3 : 0);
				JsonElement value4;
				string text = (item2.TryGetProperty("name", out value4) ? value4.GetString() : null);
				JsonElement value5;
				int value6;
				int num2 = ((item2.TryGetProperty("gameId", out value5) && value5.TryGetInt32(out value6)) ? value6 : 0);
				if (num != 0 && text != null && (num2 == 0 || num2 == 432))
				{
					res[num] = text;
				}
			}
		}
		catch
		{
		}
		return res;
	}
}
