using System;
using System.Collections.Generic;
using System.Linq;

namespace YiupiModchecker;

// Aho–Corasick over raw class bytes. The rules are ASCII; folding letters
// in the transition table avoids a conversion and a search per rule.
internal sealed class SignatureMatcher
{
	private readonly int[] _next;
	private readonly string[][] _matches;

	public SignatureMatcher(IEnumerable<string> rules)
	{
		var table = new List<int[]> { new int[256] };
		var output = new List<List<string>> { new() };
		foreach (string rule in rules.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			int state = 0;
			foreach (char c in rule.ToLowerInvariant())
			{
				if (c > 127) throw new ArgumentException("Expected an ASCII signature", nameof(rules));
				if (table[state][c] == 0)
				{
					table[state][c] = table.Count;
					table.Add(new int[256]);
					output.Add(new List<string>());
				}
				state = table[state][c];
			}
			output[state].Add(rule);
		}

		// Breadth first: each fallback row is complete before its children.
		var fallback = new int[table.Count];
		var queue = new Queue<int>(table[0].Where(s => s != 0));
		while (queue.TryDequeue(out int state))
		{
			var inherited = table[fallback[state]];
			for (int b = 0; b < 128; b++)
			{
				int child = table[state][b];
				if (child == 0) table[state][b] = inherited[b];
				else
				{
					fallback[child] = inherited[b];
					output[child].AddRange(output[inherited[b]]);
					queue.Enqueue(child);
				}
			}
		}
		_next = new int[table.Count * 256];
		for (int i = 0; i < table.Count; i++)
		{
			for (int c = 'A'; c <= 'Z'; c++) table[i][c] = table[i][c + 32];
			table[i].CopyTo(_next, i * 256);
		}
		_matches = output.Select(x => x.ToArray()).ToArray();
	}

	public void Collect(ReadOnlySpan<byte> bytes, HashSet<string> hits)
	{
		int state = 0;
		foreach (byte b in bytes)
		{
			state = _next[(state << 8) | b];
			if (state == 0) continue;
			foreach (string hit in _matches[state]) hits.Add(hit);
		}
	}
}
