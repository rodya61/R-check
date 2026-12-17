using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace YiupiModchecker;

internal static class JavaSyntax
{
	// Match comments and quoted literals before words so e.g. "class" stays a string.
	private static readonly Regex Tokens = new(
		""""
		//[^\n]* | /\*[\s\S]*?(?:\*/|\z) | """[\s\S]*?(?:"""|\z)
		| "(?:\\.|[^"\\\n])*"? | '(?:\\.|[^'\\\n])*'?
		| @[\w$.]+ | [\p{L}_$][\w$]*
		| 0[xX][\da-fA-F_]+[lL]? | 0[bB][01_]+[lL]? | \d[\d_]*(?:\.[\d_]*)?(?:[eE][+-]?[\d_]+)?[fFdDlL]?
		"""", RegexOptions.IgnorePatternWhitespace | RegexOptions.NonBacktracking);

	private static int Color(ReadOnlySpan<char> token, ReadOnlySpan<char> following)
	{
		return token[0] switch
		{
			'/' => 2,
			'"' or '\'' => 3,
			'@' => 4,
			>= '0' and <= '9' => 5,
			_ => token switch
			{
				"true" or "false" or "null" => 5,
				"abstract" or "assert" or "boolean" or "break" or "byte" or "case" or "catch" or "char"
					or "class" or "const" or "continue" or "default" or "do" or "double" or "else" or "enum"
					or "extends" or "final" or "finally" or "float" or "for" or "goto" or "if" or "implements"
					or "import" or "instanceof" or "int" or "interface" or "long" or "native" or "new" or "package"
					or "private" or "protected" or "public" or "record" or "return" or "short" or "static" or "strictfp"
					or "super" or "switch" or "synchronized" or "this" or "throw" or "throws" or "transient" or "try"
					or "var" or "void" or "volatile" or "while" or "yield" or "sealed" or "permits" => 6,
				_ when following.TrimStart().StartsWith("(") => 7,
				_ when char.IsUpper(token[0]) => 8,
				_ => 1
			}
		};
	}

	// One RTF update instead of selecting and repainting thousands of ranges.
	public static string Render(string source, int halfPoints, CancellationToken token)
	{
		var output = new StringBuilder(source.Length + 512);
		output.Append(@"{\rtf1\ansi\deff0\uc1{\fonttbl{\f0\fmodern Consolas;}}")
			.Append(@"{\colortbl;\red228\green230\blue237;\red148\green159\blue174;\red163\green214\blue145;")
			.Append(@"\red235\green198\blue119;\red251\green162\blue118;\red203\green151\blue255;")
			.Append(@"\red124\green190\blue255;\red96\green211\blue197;}\f0\fs").Append(halfPoints).Append(@"\cf1 ");
		int pos = 0;
		foreach (var match in Tokens.EnumerateMatches(source))
		{
			token.ThrowIfCancellationRequested();
			var word = source.AsSpan(match.Index, match.Length);
			int end = match.Index + match.Length;
			int color = Color(word, source.AsSpan(end));
			if (color == 1) continue;
			Append(source.AsSpan(pos, match.Index - pos));
			output.Append(@"\cf").Append(color).Append(' ');
			Append(word);
			output.Append(@"\cf1 ");
			pos = end;
		}
		Append(source.AsSpan(pos));
		// RichEdit consumes the final paragraph mark when it imports RTF.
		return output.Append(@"\par}").ToString();

		void Append(ReadOnlySpan<char> text)
		{
			foreach (char c in text)
			{
				switch (c)
				{
				case '\\' or '{' or '}': output.Append('\\').Append(c); break;
				case '\n': output.Append(@"\par "); break;
				case '\t': output.Append(@"\tab "); break;
				case >= ' ' and <= '~': output.Append(c); break;
				default: output.Append(@"\u").Append(unchecked((short)c)).Append('?'); break;
				}
			}
		}
	}
}
