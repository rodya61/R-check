using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace YiupiModchecker;

internal static class Deobf
{
	private static readonly byte[] SeedChars = new byte[26]
	{
		97, 65, 99, 67, 100, 68, 102, 70, 104, 109,
		77, 111, 79, 112, 80, 115, 83, 116, 84, 119,
		87, 95, 46, 32, 47, 167
	};

	private static readonly int[] CommonKeys = new int[24]
	{
		0, 1, 2, 3, 7, 13, 16, 23, 31, 32,
		42, 55, 64, 69, 85, 90, 96, 100, 106, 127,
		128, 170, 197, 255
	};

	private const int MinLen = 4;

	private const int MaxLen = 200;

	private const int MaxConstantsPerClass = 400;

	private const int MaxClassesPerJar = 300;

	private static List<int> CandidateKeys(byte[] data)
	{
		HashSet<int> hashSet = new HashSet<int>(CommonKeys);
		int num = Math.Min(4, data.Length);
		for (int i = 0; i < num; i++)
		{
			int num2 = (data.Length - 1 - i) & 0xFF;
			byte[] seedChars = SeedChars;
			foreach (byte b in seedChars)
			{
				hashSet.Add((data[i] ^ b) & 0xFF);
				hashSet.Add((data[i] ^ b ^ (i & 0xFF)) & 0xFF);
				hashSet.Add((data[i] ^ b ^ num2) & 0xFF);
				hashSet.Add((data[i] - b - i) & 0xFF);
				hashSet.Add((b - data[i] - i) & 0xFF);
			}
		}
		return new List<int>(hashSet);
	}

	private static void Decode(byte[] src, int key, List<string> into)
	{
		int num = src.Length;
		byte[] array = new byte[num];
		byte[] array2 = new byte[num];
		byte[] array3 = new byte[num];
		byte[] array4 = new byte[num];
		byte[] array5 = new byte[num];
		for (int i = 0; i < num; i++)
		{
			int num2 = (num - 1 - i) & 0xFF;
			array[i] = (byte)((src[i] ^ key) & 0xFF);
			array2[i] = (byte)((src[i] ^ key ^ (i & 0xFF)) & 0xFF);
			array3[i] = (byte)((src[i] ^ key ^ num2) & 0xFF);
			array4[i] = (byte)((src[i] - key - i) & 0xFF);
			array5[i] = (byte)((src[i] + key + i) & 0xFF);
		}
		into.Add(Encoding.Latin1.GetString(array));
		into.Add(Encoding.Latin1.GetString(array2));
		into.Add(Encoding.Latin1.GetString(array3));
		into.Add(Encoding.Latin1.GetString(array4));
		into.Add(Encoding.Latin1.GetString(array5));
	}

	private static List<byte[]> ReadUtf8Constants(byte[] cls)
	{
		List<byte[]> list = new List<byte[]>();
		if (cls.Length < 10)
		{
			return list;
		}
		if (cls[0] != 202 || cls[1] != 254 || cls[2] != 186 || cls[3] != 190)
		{
			return list;
		}
		int num = 8;
		int num2 = (cls[num] << 8) | cls[num + 1];
		num += 2;
		for (int i = 1; i < num2; i++)
		{
			if (num >= cls.Length)
			{
				break;
			}
			switch (cls[num++])
			{
			case 1:
			{
				if (num + 2 > cls.Length)
				{
					return list;
				}
				int num3 = (cls[num] << 8) | cls[num + 1];
				num += 2;
				if (num + num3 > cls.Length)
				{
					return list;
				}
				if (num3 >= 4 && num3 <= 200 && list.Count < 400)
				{
					byte[] array = new byte[num3];
					Buffer.BlockCopy(cls, num, array, 0, num3);
					list.Add(array);
				}
				num += num3;
				break;
			}
			case 7:
			case 8:
			case 16:
			case 19:
			case 20:
				num += 2;
				break;
			case 15:
				num += 3;
				break;
			case 3:
			case 4:
			case 9:
			case 10:
			case 11:
			case 12:
			case 17:
			case 18:
				num += 4;
				break;
			case 5:
			case 6:
				num += 8;
				i++;
				break;
			default:
				return list;
			}
		}
		return list;
	}

	public static List<string> ScanJar(string jarPath, IEnumerable<string> signatures, Action<string, string> onMatch, int budgetMs = 4000)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (string signature in signatures)
		{
			if (!string.IsNullOrEmpty(signature) && signature.Length >= 4)
			{
				list2.Add(signature);
			}
		}
		if (list2.Count == 0)
		{
			return list;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<string> list3 = new List<string>();
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			int num = 0;
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (stopwatch.ElapsedMilliseconds > budgetMs)
				{
					break;
				}
				if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase) || entry.Length <= 0 || entry.Length > 1500000)
				{
					continue;
				}
				if (++num > 300)
				{
					break;
				}
				byte[] cls;
				try
				{
					using Stream stream = entry.Open();
					using MemoryStream memoryStream = new MemoryStream();
					stream.CopyTo(memoryStream);
					cls = memoryStream.ToArray();
				}
				catch
				{
					continue;
				}
				bool bindings = ModuleRules.IsBindingTable(cls);
				foreach (byte[] item in ReadUtf8Constants(cls))
				{
					// Key 0 also emits the original strings. Don't undo the code filters.
					if ((bindings && item.AsSpan().SequenceEqual("autototem"u8)) ||
						item.AsSpan().SequenceEqual("autoSwitchBack"u8)) continue;
					if (stopwatch.ElapsedMilliseconds > budgetMs)
					{
						break;
					}
					list3.Clear();
					foreach (int item2 in CandidateKeys(item))
					{
						Decode(item, item2, list3);
					}
					foreach (string item3 in list3)
					{
						foreach (string item4 in list2)
						{
							if (!hashSet.Contains(item4) && item3.IndexOf(item4, StringComparison.OrdinalIgnoreCase) >= 0)
							{
								hashSet.Add(item4);
								list.Add(item4);
								onMatch(item4, entry.FullName);
							}
						}
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}
}
