using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace YiupiModchecker;

internal static class NtfsSearcher
{
	private struct MFT_ENUM_DATA
	{
		public ulong StartFileReferenceNumber;

		public long LowUsn;

		public long HighUsn;
	}

	#pragma warning disable CS0649 // Filled by Marshal.PtrToStructure
	private struct USN_RECORD
	{
		public uint RecordLength;

		public ushort MajorVersion;

		public ushort MinorVersion;

		public ulong FileReferenceNumber;

		public ulong ParentFileReferenceNumber;

		public long Usn;

		public long TimeStamp;

		public uint Reason;

		public uint SourceInfo;

		public uint SecurityId;

		public uint FileAttributes;

		public ushort FileNameLength;

		public ushort FileNameOffset;
	}
	#pragma warning restore CS0649

	public record FileEntry(string Name, string Path, long Size, DateTime Modified, bool IsDir = false);

	private const uint GENERIC_READ = 2147483648u;

	private const uint FILE_SHARE_READ = 1u;

	private const uint FILE_SHARE_WRITE = 2u;

	private const uint OPEN_EXISTING = 3u;

	private const uint FILE_FLAG_BACKUP_SEMANTICS = 33554432u;

	private const uint FSCTL_ENUM_USN_DATA = 590003u;

	private static readonly nint INVALID_HANDLE = new IntPtr(-1);

	private const uint FILE_ATTRIBUTE_DIRECTORY = 16u;

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, nint lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, nint hTemplateFile);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DeviceIoControl(nint hDevice, uint dwIoControlCode, nint lpInBuffer, int nInBufferSize, nint lpOutBuffer, int nOutBufferSize, out uint lpBytesReturned, nint lpOverlapped);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint hObject);

	public static async Task<List<FileEntry>> ScanAllVolumesAsync(Action<int>? onProgress = null, CancellationToken ct = default(CancellationToken))
	{
		List<FileEntry> result = new List<FileEntry>();
		IEnumerable<DriveInfo> enumerable = from d in DriveInfo.GetDrives()
			where (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady
			select d;
		foreach (DriveInfo drive in enumerable)
		{
			if (ct.IsCancellationRequested)
			{
				break;
			}
			try
			{
				if (drive.DriveFormat == "NTFS")
				{
					List<FileEntry> collection = await Task.Run(() => ScanVolume(drive.Name.TrimEnd('\\'), onProgress, result.Count, ct), ct);
					result.AddRange(collection);
				}
				else
				{
					List<FileEntry> collection2 = await Task.Run(() => ScanVolumeFallback(drive.RootDirectory.FullName, onProgress, result.Count, ct), ct);
					result.AddRange(collection2);
				}
				onProgress?.Invoke(result.Count);
			}
			catch
			{
				try
				{
					List<FileEntry> collection3 = await Task.Run(() => ScanVolumeFallback(drive.RootDirectory.FullName, onProgress, result.Count, ct), ct);
					result.AddRange(collection3);
					onProgress?.Invoke(result.Count);
				}
				catch
				{
				}
			}
		}
		return result;
	}

	private static List<FileEntry> ScanVolumeFallback(string root, Action<int>? onProgress, int baseCount, CancellationToken ct)
	{
		List<FileEntry> list = new List<FileEntry>();
		EnumerationOptions enumerationOptions = new EnumerationOptions
		{
			IgnoreInaccessible = true,
			RecurseSubdirectories = true,
			AttributesToSkip = FileAttributes.System
		};
		int num = 0;
		try
		{
			foreach (string item in Directory.EnumerateFileSystemEntries(root, "*", enumerationOptions))
			{
				if (ct.IsCancellationRequested)
				{
					break;
				}
				try
				{
					bool flag = Directory.Exists(item);
					FileInfo fileInfo = (flag ? null : new FileInfo(item));
					list.Add(new FileEntry(Path.GetFileName(item), item, fileInfo?.Length ?? 0, fileInfo?.LastWriteTime ?? DateTime.MinValue, flag));
					num++;
					if (num % 50000 == 0)
					{
						onProgress?.Invoke(baseCount + num);
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static List<FileEntry> ScanVolume(string volume, Action<int>? onProgress, int baseCount, CancellationToken ct)
	{
		nint num = CreateFile("\\\\.\\" + volume, 2147483648u, 3u, IntPtr.Zero, 3u, 33554432u, IntPtr.Zero);
		if (num == INVALID_HANDLE)
		{
			throw new UnauthorizedAccessException("Cannot open volume " + volume);
		}
		try
		{
			Dictionary<ulong, string> dictionary = new Dictionary<ulong, string>();
			Dictionary<ulong, ulong> dictionary2 = new Dictionary<ulong, ulong>();
			Dictionary<ulong, uint> dictionary3 = new Dictionary<ulong, uint>();
			Dictionary<ulong, DateTime> dictionary4 = new Dictionary<ulong, DateTime>();
			Dictionary<ulong, long> dictionary5 = new Dictionary<ulong, long>();
			ulong num2 = 1407374883553285uL;
			dictionary[num2] = volume + "\\";
			dictionary3[num2] = 16u;
			nint num3 = Marshal.AllocHGlobal(524288);
			try
			{
				MFT_ENUM_DATA structure = new MFT_ENUM_DATA
				{
					StartFileReferenceNumber = 0uL,
					LowUsn = 0L,
					HighUsn = long.MaxValue
				};
				int num4 = Marshal.SizeOf<MFT_ENUM_DATA>();
				nint num5 = Marshal.AllocHGlobal(num4);
				Marshal.StructureToPtr(structure, num5, fDeleteOld: false);
				int num6 = 0;
				uint lpBytesReturned;
				while (!ct.IsCancellationRequested && DeviceIoControl(num, 590003u, num5, num4, num3, 524288, out lpBytesReturned, IntPtr.Zero) && lpBytesReturned > 8)
				{
					long startFileReferenceNumber = Marshal.ReadInt64(num3, 0);
					structure.StartFileReferenceNumber = (ulong)startFileReferenceNumber;
					Marshal.StructureToPtr(structure, num5, fDeleteOld: false);
					nint num7 = num3 + 8;
					nint num8 = num3 + (int)lpBytesReturned;
					while (((IntPtr)num7).ToInt64() < ((IntPtr)num8).ToInt64())
					{
						USN_RECORD uSN_RECORD = Marshal.PtrToStructure<USN_RECORD>(num7);
						if (uSN_RECORD.RecordLength == 0)
						{
							break;
						}
						string value = Marshal.PtrToStringUni(num7 + uSN_RECORD.FileNameOffset, uSN_RECORD.FileNameLength / 2);
						ulong key = uSN_RECORD.FileReferenceNumber & 0xFFFFFFFFFFFFL;
						ulong value2 = uSN_RECORD.ParentFileReferenceNumber & 0xFFFFFFFFFFFFL;
						dictionary[key] = value;
						dictionary2[key] = value2;
						dictionary3[key] = uSN_RECORD.FileAttributes;
						if ((uSN_RECORD.FileAttributes & 0x10) == 0)
						{
							dictionary4[key] = DateTime.FromFileTimeUtc(uSN_RECORD.TimeStamp).ToLocalTime();
							dictionary5[key] = 0L;
						}
						num6++;
						if (num6 % 100000 == 0)
						{
							onProgress?.Invoke(baseCount + num6);
						}
						num7 += (int)uSN_RECORD.RecordLength;
					}
				}
				Marshal.FreeHGlobal(num5);
			}
			finally
			{
				Marshal.FreeHGlobal(num3);
			}
			Dictionary<ulong, string> pathCache = new Dictionary<ulong, string>();
			pathCache[num2] = volume + "\\";
			bool flag = true;
			int num9 = 512;
			while (flag && num9-- > 0)
			{
				flag = false;
				foreach (KeyValuePair<ulong, string> item in dictionary)
				{
					ulong key2 = item.Key & 0xFFFFFFFFFFFFL;
					if (pathCache.ContainsKey(key2) || (!dictionary3.TryGetValue(key2, out var value3) && !dictionary3.TryGetValue(item.Key, out value3)) || (value3 & 0x10) == 0)
					{
						continue;
					}
					if (!dictionary2.TryGetValue(key2, out var value4) && !dictionary2.TryGetValue(item.Key, out value4))
					{
						pathCache[key2] = volume + "\\" + item.Value;
						flag = true;
						continue;
					}
					ulong key3 = value4 & 0xFFFFFFFFFFFFL;
					if (pathCache.TryGetValue(key3, out string value5) || pathCache.TryGetValue(value4, out value5))
					{
						pathCache[key2] = value5.TrimEnd('\\') + "\\" + item.Value;
						flag = true;
					}
				}
			}
			List<FileEntry> list = new List<FileEntry>(dictionary.Count);
			foreach (KeyValuePair<ulong, string> item2 in dictionary)
			{
				if (ct.IsCancellationRequested)
				{
					break;
				}
				ulong key4 = item2.Key;
				uint value6;
				bool flag2 = dictionary3.TryGetValue(key4, out value6) && (value6 & 0x10) != 0;
				string value7;
				if (flag2)
				{
					ulong key5 = key4 & 0xFFFFFFFFFFFFL;
					if (!pathCache.TryGetValue(key5, out value7) && !pathCache.TryGetValue(key4, out value7))
					{
						value7 = ResolvePath(key4);
					}
				}
				else
				{
					ulong value8 = 0uL;
					if (!dictionary2.TryGetValue(key4 & 0xFFFFFFFFFFFFL, out value8) && !dictionary2.TryGetValue(key4, out value8))
					{
						value8 = num2;
					}
					value7 = ResolvePath(value8).TrimEnd('\\') + "\\" + item2.Value;
				}
				long size = 0L;
				DateTime value9;
				DateTime modified = (dictionary4.TryGetValue(key4, out value9) ? value9 : DateTime.MinValue);
				if (!flag2)
				{
					try
					{
						FileInfo fileInfo = new FileInfo(value7);
						if (fileInfo.Exists)
						{
							size = fileInfo.Length;
							modified = fileInfo.LastWriteTime;
						}
					}
					catch
					{
					}
				}
				list.Add(new FileEntry(item2.Value, value7, size, modified, flag2));
			}
			return list;
			string ResolvePath(ulong frn)
			{
				ulong key6 = frn & 0xFFFFFFFFFFFFL;
				if (pathCache.TryGetValue(key6, out string value10))
				{
					return value10;
				}
				if (pathCache.TryGetValue(frn, out value10))
				{
					return value10;
				}
				return volume + "\\";
			}
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static string BuildPath(ulong frn, Dictionary<ulong, string> names, Dictionary<ulong, ulong> parents, string volume)
	{
		Stack<string> stack = new Stack<string>();
		ulong num = frn;
		int num2 = 0;
		while (num2++ < 64)
		{
			ulong num3 = num & 0xFFFFFFFFFFFFL;
			if (!names.TryGetValue(num, out string value) && !names.TryGetValue(num3, out value))
			{
				break;
			}
			if (!parents.TryGetValue(num, out var value2) && !parents.TryGetValue(num3, out value2))
			{
				stack.Push(volume + "\\");
				break;
			}
			if (value2 == num || value2 == num3)
			{
				stack.Push(volume + "\\");
				break;
			}
			stack.Push(value);
			num = value2;
		}
		if (stack.Count == 0)
		{
			return "";
		}
		string text = string.Join("\\", stack);
		while (text.Contains("\\\\"))
		{
			text = text.Replace("\\\\", "\\");
		}
		return text;
	}

	private static ulong GetRootFrn(nint hVol, string volume)
	{
		nint num = CreateFile(volume + "\\", 2147483648u, 3u, IntPtr.Zero, 3u, 33554432u, IntPtr.Zero);
		if (num == INVALID_HANDLE)
		{
			return 1407374883553285uL;
		}
		try
		{
			return 1407374883553285uL;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	public static List<FileEntry> Filter(List<FileEntry> entries, string query)
	{
		if (string.IsNullOrWhiteSpace(query))
		{
			return entries;
		}
		query = query.ToLowerInvariant();
		List<FileEntry> list = new List<FileEntry>(256);
		foreach (FileEntry entry in entries)
		{
			if (entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
			{
				list.Add(entry);
			}
		}
		return list;
	}
}
