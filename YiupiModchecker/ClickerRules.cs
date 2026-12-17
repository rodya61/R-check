using System;
using System.Diagnostics;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;

namespace YiupiModchecker;

internal static class ClickerRules
{
	// Match a product name, not generic words like "click", "mouse" or "clicker".
	private static readonly Regex Product = new(
		@"(?:auto[\s_.-]*(?:mouse[\s_.-]*)?clicker(?:mod|fabric|forge)?|авто[\s_.-]*кликер|clickermann|fast[\s_.-]*mouse[\s_.-]*clicker|(?:op|gs)[\s_.-]*auto[\s_.-]*click)(?![a-zа-я]|[\s_.-]*(?:detector|checker|test|blocker))",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static bool Named(string? value) => value != null && Product.IsMatch(value);

	public static string? Field(string label, string? value)
	{
		if (!Named(value)) return null;
		string text = value.ReplaceLineEndings(" ").Replace('\t', ' ').Trim();
		return label + ": " + text[..Math.Min(text.Length, 200)];
	}

	public static string? MatchExe(FileInfo file)
	{
		// Read version resources as data. Never load an inspected PE as code.
		var version = FileVersionInfo.GetVersionInfo(file.FullName);
		string? reason = Field("Название продукта", version.ProductName)
			?? Field("Описание", version.FileDescription)
			?? Field("Исходное имя", version.OriginalFilename)
			?? Field("Внутреннее имя", version.InternalName)
			?? Field("Имя файла", file.Name);
		if (reason == null && !string.IsNullOrWhiteSpace(version.ProductName)) return null;

		using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using var pe = new PEReader(stream);
		var header = pe.PEHeaders.PEHeader;
		if (header == null || pe.PEHeaders.IsDll) return null;
		if (reason != null) return reason;

		// Portable versions sometimes ship with only a dialog resource, no version info.
		var directory = header.ResourceTableDirectory;
		if (directory.Size <= 0 || !pe.PEHeaders.TryGetDirectoryOffset(directory, out int offset)) return null;
		stream.Position = offset;
		byte[] data = new byte[Math.Min(directory.Size, 512 * 1024)];
		stream.ReadExactly(data);
		if (data.AsSpan().IndexOf(Interval) >= 0 && data.AsSpan().IndexOf(Repeat) >= 0 &&
			data.AsSpan().IndexOf(ClickType) >= 0)
			return "Ресурсы окна: Click interval, Click repeat, Click type";
		return null;

	}

	private static readonly byte[] Interval = Encoding.Unicode.GetBytes("Click interval");
	private static readonly byte[] Repeat = Encoding.Unicode.GetBytes("Click repeat");
	private static readonly byte[] ClickType = Encoding.Unicode.GetBytes("Click type");
}
