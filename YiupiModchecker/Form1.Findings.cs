using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YiupiModchecker;

public partial class Form1
{
	// Each scan worker owns its index. Keep entry names, never the decompressed classes.
	private sealed class Findings(FileInfo file, string? nested = null)
	{
		public readonly FileInfo File = file;
		public string? FileReason;
		public readonly List<string> Hints = new();
		private readonly Dictionary<string, HashSet<string>> _locations = new(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<(string Hint, string Entry), string> _highlights = new();
		private readonly DateTime _modified = file.LastWriteTimeUtc;
		public string DisplayName => File.Name + (nested == null ? "" : " → " + Path.GetFileName(nested));

		public void Link(string hint, string entry, string? highlight = null)
		{
			if (!_locations.TryGetValue(hint, out var names))
				_locations[hint] = names = new(StringComparer.Ordinal);
			names.Add(entry);
			if (highlight != null) _highlights[(hint, entry)] = highlight;
		}

		public string Highlight(string hint, string entry) =>
			ModuleRules.IsModule(hint) ? ModuleRules.ClassName(hint) :
				_highlights.TryGetValue((hint, entry), out var term) ? term : Token(hint);

		public void LinkPaths(ZipArchive zip)
		{
			if (Hints.Count == 0) return;
			foreach (var entry in zip.Entries)
			{
				if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase)) continue;
				string path = entry.FullName.Replace('\\', '/');
				foreach (string hint in Hints)
					if (path.Contains(hint, StringComparison.OrdinalIgnoreCase)) Link(hint, entry.FullName);
			}
		}

		public int Count(string hint) => _locations.TryGetValue(hint, out var names) ? names.Count : 0;

		public string[] Classes(string hint)
		{
			if (!_locations.TryGetValue(hint, out var names)) return [];
			return names.OrderByDescending(n => Path.GetFileNameWithoutExtension(n).Equals(Token(hint), StringComparison.OrdinalIgnoreCase))
				.ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
		}

		public static string Token(string hint) =>
			ModuleRules.IsModule(hint) ? hint[ModuleRules.Prefix.Length..] :
				Path.GetFileName(hint.Replace('\\', '/').TrimEnd('/')).Replace("[обфускация] ", "");

		public byte[] ReadClass(string path, CancellationToken token)
		{
			using var archive = ZipFile.OpenRead(File.FullName);
			if (System.IO.File.GetLastWriteTimeUtc(File.FullName) != _modified)
				throw new IOException("Архив изменился после проверки. Проверьте мод ещё раз.");
			if (nested == null) return Read(archive, path, 4 * 1024 * 1024);
			using var buffer = new MemoryStream(Read(archive, nested, 64 * 1024 * 1024), writable: false);
			using var inner = new ZipArchive(buffer, ZipArchiveMode.Read);
			return Read(inner, path, 4 * 1024 * 1024);

			byte[] Read(ZipArchive zip, string name, int max)
			{
				var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Запись не найдена: " + name);
				if (entry.Length > max) throw new InvalidDataException("Запись слишком велика для просмотра.");
				using var stream = entry.Open();
				byte[] bytes = new byte[entry.Length];
				for (int pos = 0; pos < bytes.Length; pos += 65536)
				{
					token.ThrowIfCancellationRequested();
					stream.ReadExactly(bytes.AsSpan(pos, Math.Min(bytes.Length - pos, 65536)));
				}
				return bytes;
			}
		}
	}

	private sealed record ClassView(string Text, string Mode, string Note = "");

	private static ClassView BytecodeView(byte[] bytes, string term)
	{
		var cf = ClassFileParser.Parse(bytes);
		string body = "";
		if (cf != null)
		{
			try { body = ClassFileParser.Disassemble(cf); }
			catch (Exception ex) when (ex is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { }
		}
		if (body.Length > 0 && body.Contains(term, StringComparison.OrdinalIgnoreCase))
			return new ClassView(body, "Байткод");

		// An annotation or an unused string can exist only in the constant pool.
		var constants = new StringBuilder();
		if (cf != null)
			for (int i = 1; i < cf.CP.Length; i++)
				if (cf.CP[i] is CpUtf8 s && s.Value.Contains(term, StringComparison.OrdinalIgnoreCase))
					constants.AppendLine($"    #{i}  {cf.CpStr(i)}");
		if (constants.Length > 0)
			return new ClassView(body + "\n// Пул констант\n" + constants, "Константы", "Совпадение в данных класса");

		string raw = Encoding.Latin1.GetString(bytes);
		int offset = raw.IndexOf(term, StringComparison.OrdinalIgnoreCase);
		if (offset >= 0)
		{
			int start = Math.Max(0, offset - 72);
			var excerpt = raw.Substring(start, Math.Min(raw.Length - start, term.Length + 144));
			var printable = new string(excerpt.Select(c => char.IsControl(c) ? '·' : c).ToArray());
			return new ClassView(body + $"\n// Байты класса, смещение 0x{offset:X}\n{printable}", "Данные класса");
		}
		return body.Length > 0
			? new ClassView(body, "Байткод", "Прямого текстового совпадения в коде нет")
			: new ClassView("Не удалось разобрать этот класс.", "Данные класса");
	}

	// Only the selected class goes to Fernflower. Never execute the inspected JAR or use
	// an archive-controlled entry name as a filesystem path.
	private static async Task<string> JavaSource(byte[] bytes, bool allowDownload, CancellationToken token)
	{
		int? version = GetJavaMajorVersion();
		if (version == null) throw new InvalidOperationException("Java не найдена");
		bool legacy = version is > 0 and < 21;
		string engine = legacy ? FernflowerLegacyPath : FernflowerPath;
		if (allowDownload)
			await EnsureFernflowerJar(engine, legacy ? FernflowerLegacyUrl : FernflowerUrl, null, token);
		else if (!File.Exists(engine))
			throw new FileNotFoundException("Декомпилятор не загружен");
		var dir = Directory.CreateTempSubdirectory("r-check-view-");
		try
		{
			string input = Path.Combine(dir.FullName, "Selected.class");
			string output = dir.CreateSubdirectory("out").FullName;
			await System.IO.File.WriteAllBytesAsync(input, bytes, token);
			var info = new ProcessStartInfo(JavaExe())
			{
				CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = dir.FullName,
				ArgumentList = { "-Xmx384m", "-cp", engine, "org.jetbrains.java.decompiler.main.decompiler.ConsoleDecompiler",
					"-log=ERROR", "-dgs=1", "-hdc=0", "-hes=1", "-nls=1", input, output }
			};
			token.ThrowIfCancellationRequested();
			using var proc = Process.Start(info) ?? throw new IOException("Не удалось запустить Java");
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromSeconds(25));
			try { await proc.WaitForExitAsync(timeout.Token); }
			catch (OperationCanceledException)
			{
				if (!proc.HasExited) proc.Kill(true);
				await proc.WaitForExitAsync();
				throw;
			}
			string path = Path.Combine(output, "Selected.java");
			if (proc.ExitCode != 0 || !System.IO.File.Exists(path) || new FileInfo(path).Length is 0 or > 8_000_000)
				throw new InvalidDataException("Нет исходного текста");
			return await System.IO.File.ReadAllTextAsync(path, token);
		}
		finally
		{
			try { dir.Delete(true); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}
}
