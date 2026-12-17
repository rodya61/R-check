using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace YiupiModchecker;

public partial class Form1
{
	private CancellationTokenSource? _scan;
	private bool _offline;
	private bool _lastOffline;
	private readonly ConcurrentDictionary<string, byte> _unreadable = new(StringComparer.OrdinalIgnoreCase);
	private static readonly HashSet<string> Markers = new(StringComparer.OrdinalIgnoreCase)
	{
		"fabric.mod.json", "mods.toml", "mcmod.info", "quilt.mod.json", "neoforge.mods.toml",
		"META-INF/mods.toml", "META-INF/neoforge.mods.toml"
	};

	private sealed class ScanResults
	{
		public readonly ConcurrentBag<(string Name, string Path, string? Zone)> Verified = new();
		public readonly ConcurrentBag<(string File, string Path, string? Zone)> Unknown = new();
		public readonly ConcurrentBag<Findings> Cheats = new();
		public readonly ConcurrentBag<Findings> Blocked = new();
		public readonly ConcurrentBag<Findings> Processed = new();
	}

	private sealed record Candidate(FileInfo File, string Hash, bool Library);

	private async Task RunScan(string root, bool wholePc)
	{
		if (_scan != null) return;
		using var stop = new CancellationTokenSource();
		_scan = stop;
		var token = stop.Token;
		var stopwatch = Stopwatch.StartNew();
		var onlyLoaded = _onlyLoadedMods;
		_lastOffline = _offline;
		_dbFailed.Clear();
		_unreadable.Clear();
		SetBtns(false);
		SetPb(0, "Поиск файлов…");
		ShowHint("Ищем моды и автокликеры", "Проверку можно прервать клавишей Esc");
		try
		{
			// Only inspect running JVMs when explicitly requested.
			_loadedJars = onlyLoaded
				? await Task.Run(RuntimeScan.LoadedJarPaths, token).WaitAsync(token)
				: new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			var files = onlyLoaded
				? _loadedJars.Where(File.Exists).Select(p => new FileInfo(p)).ToList()
				: await Task.Run(() => CollectFiles(root, wholePc, token), token);
			token.ThrowIfCancellationRequested();
			if (files.Count == 0)
			{
				ShowHint(onlyLoaded ? "Нет загруженных модов" : "Файлы не найдены",
					onlyLoaded ? "Запустите Minecraft или отключите фильтр в настройках" : "Выберите папку с JAR или EXE");
				SetPb(100, "Нет файлов для проверки");
				return;
			}
			int executables = files.Count(f => IsExe(f.FullName));
			string counts = $"архивов: {files.Count - executables}  ·  EXE: {executables}";
			ShowHint("Проверяем файлы", counts);
			var progress = new Progress<(int Percent, string Text)>(p =>
			{
				if (_scan == stop && !token.IsCancellationRequested) SetPb(p.Percent, p.Text);
			});
			var results = await Task.Run(() => ScanFiles(files, _lastOffline, progress, token), token);
			token.ThrowIfCancellationRequested();
			var verified = results.Verified.ToList();
			var unknown = results.Unknown.ToList();
			if (!_lastOffline && CurseForge.HasKey && unknown.Count > 0)
			{
				SetPb(98, "Сверка с CurseForge…");
				var paths = unknown.Select(x => x.Path).Where(p => !_unreadable.ContainsKey(p)).ToList();
				var matches = await Task.Run(() => CurseForge.MatchAsync(paths), token).WaitAsync(token);
				foreach (var pair in matches) verified.Add((pair.Value, pair.Key, ZoneId(pair.Key)));
				unknown.RemoveAll(x => matches.ContainsKey(x.Path));
			}
			token.ThrowIfCancellationRequested();
			SetStat(_lV, verified.Count);
			SetStat(_lU, unknown.Count);
			SetStat(_lC, results.Cheats.Count);
			SetStat(_lB, results.Blocked.Count);
			PopulateResults(verified, unknown, results.Cheats.ToList(), results.Blocked.ToList(), results.Processed.ToList());
			if (_resultSections.Count == 0)
			{
				if (_unreadable.Count != 0) ShowHint("Проверка неполная", $"Не удалось прочитать файлов: {_unreadable.Count}");
				else ShowHint("Совпадений нет", "Моды и признаки автокликеров не найдены");
			}
			SetPb(100, $"Готово за {stopwatch.Elapsed.TotalSeconds:0.0} с  ·  {counts}");
			Append($"Файлов: {files.Count}   •   База недоступна: {_dbFailed.Count}   •   Ошибок чтения: {_unreadable.Count}", C.T2);
			if (!_lastOffline) await Task.Run(SaveVerifiedCache);
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			SetPb(0, "Проверка отменена");
			ShowHint("Проверка отменена", "Выберите папку или запустите проверку снова");
		}
		catch (Exception ex)
		{
			SetPb(0, "Ошибка проверки");
			ShowHint("Не удалось завершить проверку", ex.Message);
			Append(ex.Message, C.Red);
		}
		finally
		{
			_scan = null;
			if (!IsDisposed) SetBtns(true);
		}
	}

	private async Task<ScanResults> ScanFiles(List<FileInfo> files, bool offline,
		IProgress<(int, string)> progress, CancellationToken token)
	{
		var results = new ScanResults();
		var options = new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 1, 8) };
		int completed = 0, serviceFailures = 0;
		// Network batches are independent of the number of local workers.
		foreach (var batch in files.Chunk(150))
		{
			var candidates = new ConcurrentBag<Candidate>();
			progress.Report((completed * 97 / files.Count, $"Чтение файлов  ·  {completed} / {files.Count}"));
			Parallel.ForEach(batch, options, file =>
			{
				try
				{
					if (IsExe(file.FullName))
					{
						if (ClickerRules.MatchExe(file) is { } reason)
						{
							var match = new Findings(file) { FileReason = reason };
							match.Hints.Add("AutoClicker · EXE");
							results.Cheats.Add(match);
						}
						return;
					}
					var candidate = Prepare(file, results, token);
					if (candidate != null) candidates.Add(candidate);
				}
				catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
					or BadImageFormatException or System.ComponentModel.Win32Exception)
				{
					Unreadable(file);
				}
			});

			var pending = candidates.Select(c => c.Hash).Distinct().Where(h => !TryGetFreshCache(h, out _)).ToArray();
			if (!offline && pending.Length != 0)
			{
				progress.Report(((completed * 3 + batch.Length) * 32 / files.Count, $"Сверка с базами  ·  {pending.Length}"));
				var hits = await ModrinthBatch.Lookup(Http, pending, token);
				if (hits != null)
					foreach (var hash in pending)
						if (hits.TryGetValue(hash, out var title)) PutCache(hash, title, "modrinth");
				await Parallel.ForEachAsync(pending, options, async (hash, ct) =>
				{
					if (hits?.ContainsKey(hash) == true || Volatile.Read(ref serviceFailures) >= 8) return;
					var (ok, title) = await ModrinthBatch.Megabase(Http, hash, ct);
					if (!ok) Interlocked.Increment(ref serviceFailures);
					else if (title != null) PutCache(hash, title, "megabase");
					else if (hits != null) PutCache(hash, null, "miss");
				});
			}
			progress.Report(((completed * 3 + batch.Length * 2) * 32 / files.Count, "Проверка классов и вложенных JAR…"));
			Parallel.ForEach(candidates, options, item =>
			{
				var file = item.File;
				try
				{
					if (TryGetFreshCache(item.Hash, out var cached))
					{
						if (cached.Title != null)
						{
							results.Verified.Add((cached.Title, file.FullName, ZoneId(file.FullName)));
							return;
						}
					}
					else if (!offline) _dbFailed.TryAdd(file.FullName, 0);
					InspectUnknown(file, item.Library, results, token);
				}
				catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
				{
					Unreadable(file);
				}
			});
			completed += batch.Length;
		}
		return results;

		void Unreadable(FileInfo file)
		{
			_unreadable.TryAdd(file.FullName, 0);
			if (!IsExe(file.FullName)) results.Unknown.Add((file.Name, file.FullName, null));
		}
	}

	private static (bool ServerOnly, string? Clicker) ReadModInfo(ZipArchive zip)
	{
		// Multi-platform server plugins can also have a Fabric descriptor. Do not
		// exclude mixed client/server jars or rely on the plugin name or directory.
		var metadata = zip.GetEntry("fabric.mod.json");
		if (metadata == null || metadata.Length > 256 * 1024) return default;
		try
		{
			using var stream = metadata.Open();
			using var document = JsonDocument.Parse(stream);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object) return default;
			if (root.TryGetProperty("environment", out var environment) && environment.ValueKind == JsonValueKind.String &&
				environment.ValueEquals("server") && root.TryGetProperty("entrypoints", out var entries) &&
				entries.ValueKind == JsonValueKind.Object && entries.TryGetProperty("server", out _) &&
				!entries.TryGetProperty("client", out _) && !entries.TryGetProperty("main", out _) &&
				zip.Entries.All(e => e == metadata || !Markers.Contains(e.FullName) || ServerSideToml(e)))
				return (true, null);
			foreach (var field in new[] { "id", "name" })
				if (root.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String &&
					ClickerRules.Field("fabric.mod.json · " + field, value.GetString()) is { } reason) return (false, reason);
			return default;
		}
		catch (JsonException) { return default; }
	}

	private static bool ServerSideToml(ZipArchiveEntry entry)
	{
		if (!entry.FullName.EndsWith("mods.toml", StringComparison.OrdinalIgnoreCase) || entry.Length > 256 * 1024)
			return false;
		using var reader = new StreamReader(entry.Open());
		var sides = Regex.Matches(reader.ReadToEnd(), @"(?im)^[ \t]*side[ \t]*=[ \t]*[""'](\w+)[""']");
		return sides.Count > 0 && sides.All(m => m.Groups[1].Value.Equals("SERVER", StringComparison.OrdinalIgnoreCase));
	}

	private static bool NeedsCodeCheck(ZipArchiveEntry entry)
	{
		if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase)) return false;
		string name = entry.Name;
		return MacroRules.IsCandidate(name) || (ModuleRules.IsCandidate(name) &&
			(name.StartsWith("AutoClicker", StringComparison.OrdinalIgnoreCase) ||
				entry.FullName.Contains("module", StringComparison.OrdinalIgnoreCase)));
	}

	private static bool IsBlockedHit(string hint) => ModuleRules.IsModule(hint)
		? !ModuleRules.IsCheatModule(hint) : BannedStrings.Contains(hint, StringComparer.OrdinalIgnoreCase);

	private static Candidate? Prepare(FileInfo file, ScanResults results, CancellationToken token)
	{
		var path = file.FullName;
		bool library = path.Contains(@"\libraries\", StringComparison.OrdinalIgnoreCase);
		if (path.Contains(@"\remap\", StringComparison.OrdinalIgnoreCase) || ShouldSkipLauncherInfraJar(path)) return null;
		if (IsBvCheatFileName(file.Name))
		{
			using var archive = ZipFile.OpenRead(path);
			results.Cheats.Add(BuildDetails(file, archive, "BV mod", token));
			return null;
		}
		var mode = library ? GetLibraryScanMode(path, file.Length) : LibraryScanMode.Full;
		if (mode == LibraryScanMode.Skip) return null;
		using var zip = ZipFile.OpenRead(path);
		if (!library && !zip.Entries.Any(e => Markers.Contains(e.FullName))) return null;
		var info = ReadModInfo(zip);
		if (info.ServerOnly) return null;
		string? clicker = info.Clicker ?? ClickerRules.Field("Имя JAR", file.Name);
		if (IsRemapCachePath(path))
		{
			var copy = new Findings(file);
			copy.Hints.AddRange(ReadSignatures(zip, path, token, copy));
			results.Processed.Add(copy);
			return null;
		}
		bool classesOnly = mode == LibraryScanMode.BannedClassOnly || path.Contains(@"\meta\libraries\", StringComparison.OrdinalIgnoreCase);
		var cheat = classesOnly ? null : CheatNames.FirstOrDefault(s => file.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
		var blocked = classesOnly ? null : BannedNames.FirstOrDefault(s => file.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
		if (library && cheat == null && blocked == null)
		{
			(cheat, blocked) = ClassHints(zip, path);
		}
		if (cheat != null || blocked != null)
		{
			(cheat != null ? results.Cheats : results.Blocked).Add(BuildDetails(file, zip, cheat ?? blocked, token));
			return null;
		}
		if (clicker != null || zip.Entries.Any(NeedsCodeCheck))
		{
			var findings = new Findings(file);
			var hints = ReadSignatures(zip, path, token, findings);
			if (clicker != null && !hints.Any(h => h.Contains("AutoClicker", StringComparison.OrdinalIgnoreCase)))
			{
				findings.FileReason = clicker;
				hints.Insert(0, "AutoClicker · JAR");
			}
			if (clicker != null || hints.Any(MacroRules.IsRule) || hints.Any(ModuleRules.IsModule))
			{
				findings.Hints.AddRange(hints);
				(clicker != null || hints.Any(MacroRules.IsRule) || hints.Any(ModuleRules.IsCheatModule)
					? results.Cheats : results.Blocked).Add(findings);
				return null;
			}
		}
		if (classesOnly) return null;
		return new Candidate(file, Sha1(path), library);
	}

	private static void InspectUnknown(FileInfo file, bool library, ScanResults results, CancellationToken token)
	{
		var path = file.FullName;
		using var zip = ZipFile.OpenRead(path);
		if (library && (_libraryWhitelist.Any(s => file.Name.StartsWith(s, StringComparison.OrdinalIgnoreCase))
			|| !zip.Entries.Any(e => Markers.Contains(e.FullName)))) return;
		var (cheat, blocked) = ClassHints(zip, path);
		var findings = new Findings(file);
		var hints = ReadSignatures(zip, path, token, findings);
		blocked ??= hints.FirstOrDefault(IsBlockedHit);
		if (cheat != null || blocked != null)
		{
			var details = BuildDetails(file, zip, cheat ?? blocked, token, findings, hints);
			(cheat != null || hints.Any(ModuleRules.IsCheatModule) || hints.Any(MacroRules.IsRule)
				? results.Cheats : results.Blocked).Add(details);
			return;
		}
		if (hints.Count == 1 && hints[0].Equals("JumpReset", StringComparison.OrdinalIgnoreCase)) hints.Clear();
		if (CheckObfuscatedClasses(path, findings).found) AddObfDummyHint(hints);
		token.ThrowIfCancellationRequested();
		if (hints.Count == 0)
			hints.AddRange(Deobf.ScanJar(path, AllCheatSignatures, (hit, entry) =>
				findings.Link("[обфускация] " + hit, entry)).Select(h => "[обфускация] " + h));
		if (hints.Count > 0)
		{
			findings.Hints.AddRange(hints);
			results.Cheats.Add(findings);
		}
		else if (TryScanNestedJars(file, out var nested, out var isBlocked, token))
			(isBlocked ? results.Blocked : results.Cheats).Add(nested);
		else results.Unknown.Add((file.Name, path, ZoneId(path)));
	}

	private static (string? Cheat, string? Blocked) ClassHints(ZipArchive zip, string path)
	{
		var names = string.Join('\n', zip.Entries.Select(e => e.FullName));
		bool Match(string s) => names.Contains(s, StringComparison.OrdinalIgnoreCase) && !IsNeverReportHit(s)
			&& (!IsFreeCamHit(s) || !IsLegitVoiceChatMod(path));
		return (CheatClassPaths.FirstOrDefault(Match), BannedClassPaths.FirstOrDefault(Match));
	}

	private static Findings BuildDetails(FileInfo file, ZipArchive zip, string primary, CancellationToken token,
		Findings? findings = null, List<string>? hits = null)
	{
		var path = file.FullName;
		findings ??= new Findings(file);
		var details = findings.Hints;
		details.Add(primary);
		AddHint(details, FindClassPath(path, CheatClassPaths));
		AddHint(details, FindClassPath(path, BannedClassPaths));
		foreach (var item in FindClassesByToken(path, primary)) AddHint(details, item);
		findings.LinkPaths(zip);
		hits ??= ReadSignatures(zip, path, token, findings);
		foreach (var item in hits) AddHint(details, item);
		if (CheckObfuscatedClasses(path, findings).found) AddObfDummyHint(details);
		return findings;
	}

	private static readonly Lazy<SignatureMatcher> Matcher = new(() =>
		new SignatureMatcher(StrongCheatStrings.Concat(ExtraCheatStrings).Concat(BannedStrings).Concat(MacroRules.Prefilter)));

	private static List<MacroRules.Match>? MatchClass(string fileName, ReadOnlySpan<byte> bytes, HashSet<string> strings)
	{
		strings.Clear();
		Matcher.Value.Collect(bytes, strings);
		ModuleRules.Collect(fileName, bytes, strings);
		return MacroRules.Resolve(bytes, strings);
	}

	// One decompression per class for all signature groups. Reuse buffers across entries.
	private static List<string> ReadSignatures(ZipArchive zip, string? path, CancellationToken token, Findings findings)
	{
		var hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var local = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		byte[] bytes = Array.Empty<byte>();
		try
		{
			foreach (var entry in zip.Entries)
			{
				token.ThrowIfCancellationRequested();
				if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase) || entry.Length is 0 or > 1_500_000) continue;
				int size = (int)entry.Length;
				if (size > bytes.Length)
				{
					var larger = ArrayPool<byte>.Shared.Rent(size);
					if (bytes.Length != 0) ArrayPool<byte>.Shared.Return(bytes);
					bytes = larger;
				}
				using var stream = entry.Open();
				stream.ReadExactly(bytes.AsSpan(0, size));
				var rules = MatchClass(entry.Name, bytes.AsSpan(0, size), local);
				if (rules != null)
					foreach (var rule in rules)
					{
						hits.Add(rule.Label);
						findings.Link(rule.Label, entry.FullName, rule.Highlight);
					}
				foreach (string hit in local)
				{
					hits.Add(hit);
					findings.Link(hit, entry.FullName);
				}
			}
		}
		finally
		{
			if (bytes.Length != 0) ArrayPool<byte>.Shared.Return(bytes);
		}
		ModuleRules.RemoveDuplicateStrings(hits);
		var ordered = hits.OrderByDescending(MacroRules.IsRule).ThenByDescending(ModuleRules.IsModule)
			.ThenBy(h => h, StringComparer.OrdinalIgnoreCase).ToList();
		return path == null ? ordered.Where(h => !IsNeverReportHit(h)).ToList() : FilterHits(ordered, path);
	}

	private static bool IsExe(string path) => path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
	private static bool IsScanFile(string path) => (IsExe(path) || path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
		&& File.Exists(path);

	private static List<FileInfo> CollectFiles(string root, bool wholePc, CancellationToken token)
	{
		if (!wholePc && IsScanFile(root)) return [new FileInfo(root)];
		var roots = wholePc ? DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady)
			.Select(d => d.RootDirectory.FullName).ToArray() : new[] { root };
		var files = new ConcurrentBag<FileInfo>();
		var applications = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
			.Select(Environment.GetFolderPath).Where(p => p.Length != 0).ToArray();
		Parallel.ForEach(roots, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 3 }, start =>
		{
			var pending = new Stack<DirectoryInfo>();
			pending.Push(new DirectoryInfo(start));
			var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
			while (pending.TryPop(out var folder))
			{
				token.ThrowIfCancellationRequested();
				bool exeOnly = wholePc && applications.Any(p => folder.FullName.StartsWith(p, StringComparison.OrdinalIgnoreCase));
				if (wholePc && !exeOnly && ShouldSkipDir(folder.FullName)) continue;
				bool packs = wholePc && new[] { "resourcepacks", "shaderpacks", "texturepacks" }
					.Any(s => (folder.FullName + "\\").Contains($"\\{s}\\", StringComparison.OrdinalIgnoreCase));
				try
				{
					foreach (var item in folder.EnumerateFileSystemInfos("*", options))
					{
						token.ThrowIfCancellationRequested();
						if (item is DirectoryInfo sub)
						{
							if (wholePc || !SkipDirs.Any(s => s.AsSpan().Trim('\\').Equals(sub.Name, StringComparison.OrdinalIgnoreCase)))
								pending.Push(sub);
						}
						else if (item is FileInfo file)
						{
							if (IsExe(file.FullName)) files.Add(file);
							else if (exeOnly) continue;
							else if (file.Extension.Equals(".jar", StringComparison.OrdinalIgnoreCase))
							{
								if (wholePc && (file.Length < 1024 || SkipFilePaths.Any(s => file.FullName.Contains(s, StringComparison.OrdinalIgnoreCase)))) continue;
								if (!wholePc && file.Name.Contains('$')) continue;
								if (!ShouldSkipLauncherInfraJar(file.FullName)) files.Add(file);
							}
							else if (packs && file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) && ZipContainsJavaCode(file.FullName))
								files.Add(file);
						}
					}
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
			}
		});
		return FilterRemapDuplicates(files.DistinctBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).ToList());
	}
}
