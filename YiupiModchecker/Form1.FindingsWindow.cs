using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YiupiModchecker;

public partial class Form1
{
	private FindingsWindow? _inspector;

	private void OpenFindings(Findings findings)
	{
		if (_inspector is { IsDisposed: false } current)
		{
			if (current.Source == findings)
			{
				if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
				current.Activate();
				return;
			}
			current.Close();
		}
		_inspector = new FindingsWindow(findings) { Icon = Icon };
		_inspector.FormClosed += (_, _) => _inspector = null;
		_inspector.Show(this);
	}

	private sealed class FindingsWindow : Form
	{
		public readonly Findings Source;
		private readonly RoundInput _filter = new() { Dock = DockStyle.Top, Height = 34 };
		private readonly ListBox _list = new()
		{
			Dock = DockStyle.Fill, BackColor = C.Card, ForeColor = C.T1, BorderStyle = BorderStyle.None,
			IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, AccessibleName = "Совпадения"
		};
		private readonly RichTextBox _code = new()
		{
			Dock = DockStyle.Fill, BackColor = C.Card, ForeColor = C.T1, BorderStyle = BorderStyle.None,
			ReadOnly = true, WordWrap = false, DetectUrls = false, Font = new Font("Consolas", 10.5f),
			ScrollBars = RichTextBoxScrollBars.Both, AccessibleName = "Код класса", ShortcutsEnabled = true
		};
		private readonly Label _title = Caption("", true);
		private readonly Label _class = Caption("");
		private readonly Label _status = Caption("");
		private readonly Panel _numbers = new() { Dock = DockStyle.Left, Width = 60, BackColor = C.Card };
		private readonly FlatBtn _java = Button("Java", 76);
		private readonly FlatBtn _bytecode = Button("Байткод", 94);
		private readonly FlatBtn _prevClass = Button("‹", 34);
		private readonly FlatBtn _nextClass = Button("›", 34);
		private readonly FlatBtn _prevHit = Button("↑", 34);
		private readonly FlatBtn _nextHit = Button("↓", 34);
		private readonly List<int> _positions = new();
		private readonly ToolTip _tips = new();
		private readonly Dictionary<string, string> _javaCache = new(StringComparer.Ordinal);
		private string[] _classes = [];
		private int _classIndex;
		private int _hitIndex;
		private string _term = "";
		private string _mode = "";
		private bool _preferJava = File.Exists(FernflowerPath) || File.Exists(FernflowerLegacyPath);
		private CancellationTokenSource? _loading;

		private static Label Caption(string text, bool heading = false) => new()
		{
			Text = text, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
			Font = new Font(heading ? "Segoe UI Semibold" : "Segoe UI", heading ? 11 : 9.5f),
			ForeColor = heading ? C.Title : C.T2, Dock = DockStyle.Fill
		};

		private static FlatBtn Button(string text, int width) => new(text, C.Input, C.T1, C.NavHover)
		{
			Size = new Size(width, 32), Margin = new Padding(6, 0, 0, 0)
		};

		private static Panel Bar(Label caption, params FlatBtn[] buttons)
		{
			var bar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.Transparent };
			var actions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false,
				Padding = new Padding(0, 7, 0, 0), BackColor = Color.Transparent };
			actions.Controls.AddRange(buttons);
			bar.Controls.Add(caption);
			bar.Controls.Add(actions);
			return bar;
		}

		public FindingsWindow(Findings source)
		{
			Source = source;
			SuspendLayout();
			Text = "Совпадения — " + source.DisplayName + "  ·  R-check";
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			BackColor = C.Bg;
			ForeColor = C.T1;
			Font = new Font("Segoe UI", 9.5f);
			ClientSize = new Size(1080, 680);
			Padding = new Padding(16, 6, 16, 14);
			var top = Bar(Caption(source.DisplayName, true), _java, _bytecode);
			_java.Segment = _bytecode.Segment = true;
			_tips.SetToolTip(_java, "Декомпилировать класс в Java. При первом запуске загрузится Fernflower.");
			_tips.SetToolTip(_bytecode, "Показать инструкции JVM без подключения к сети");
			_java.Click += (_, _) => { _preferJava = true; LoadClass(explicitJava: true); };
			_bytecode.Click += (_, _) => { _preferJava = false; LoadClass(); };

			var left = new CardPanel { Dock = DockStyle.Left, Width = 252, Padding = new Padding(12, 0, 12, 12) };
			_filter.Box.PlaceholderText = "Найти сигнатуру  ·  Ctrl+F";
			_filter.Box.AccessibleName = "Поиск по совпадениям";
			_filter.Box.TextChanged += (_, _) => Filter();
			_filter.Box.KeyDown += (_, e) =>
			{
				if (e.KeyCode is Keys.Enter or Keys.Down) { e.SuppressKeyPress = true; _list.Focus(); }
			};
			_list.DrawItem += DrawFinding;
			_list.SelectedIndexChanged += (_, _) =>
			{
				if (_list.SelectedItem is not string hint) return;
				_classes = Source.Classes(hint);
				_classIndex = 0;
				LoadClass();
			};
			left.Controls.Add(_list);
			left.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10, BackColor = C.Card });
			left.Controls.Add(_filter);
			left.Controls.Add(Bar(_title));

			var right = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 0, 12, 2) };
			var bottom = Bar(_status, _prevHit, _nextHit);
			bottom.Dock = DockStyle.Bottom;
			_code.HandleCreated += (_, _) => NativeScroll.SetWindowTheme(_code.Handle, "DarkMode_Explorer", null);
			_list.HandleCreated += (_, _) => NativeScroll.SetWindowTheme(_list.Handle, "DarkMode_Explorer", null);
			_code.VScroll += (_, _) => _numbers.Invalidate();
			_code.TextChanged += (_, _) => _numbers.Invalidate();
			_code.ZoomFactor = 1;
			_numbers.Paint += DrawLineNumbers;
			right.Controls.Add(_code);
			right.Controls.Add(_numbers);
			right.Controls.Add(bottom);
			right.Controls.Add(Bar(_class, _prevClass, _nextClass));
			Controls.Add(right);
			Controls.Add(new Panel { Dock = DockStyle.Left, Width = 12 });
			Controls.Add(left);
			Controls.Add(top);
			Bind(_prevClass, "Предыдущий класс  ·  Alt+←", () => ChangeClass(-1));
			Bind(_nextClass, "Следующий класс  ·  Alt+→", () => ChangeClass(1));
			Bind(_prevHit, "Предыдущее вхождение  ·  Shift+F3", () => Jump(-1));
			Bind(_nextHit, "Следующее вхождение  ·  F3", () => Jump(1));
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			ResumeLayout(true);
			MinimumSize = LogicalToDeviceUnits(new Size(780, 470));
			Shown += (_, _) =>
			{
				var work = Screen.FromControl(this).WorkingArea;
				if (Width > work.Width || Height > work.Height) WindowState = FormWindowState.Maximized;
				_list.ItemHeight = LogicalToDeviceUnits(49);
				Filter();
			};
			DpiChanged += (_, _) => _list.ItemHeight = LogicalToDeviceUnits(49);
			FormClosed += (_, _) => { _loading?.Cancel(); _tips.Dispose(); };

			void Bind(FlatBtn button, string name, Action action)
			{
				button.AccessibleName = name;
				_tips.SetToolTip(button, name);
				button.Click += (_, _) => action();
			}
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			int dark = 1;
			try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); }
			catch (DllNotFoundException) { }
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			switch (keyData)
			{
				case Keys.Escape: Close(); return true;
				case Keys.Control | Keys.F: _filter.Box.Focus(); _filter.Box.SelectAll(); return true;
				case Keys.F3: Jump(1); return true;
				case Keys.Shift | Keys.F3: Jump(-1); return true;
				case Keys.Alt | Keys.Left: ChangeClass(-1); return true;
				case Keys.Alt | Keys.Right: ChangeClass(1); return true;
				default: return base.ProcessCmdKey(ref msg, keyData);
			}
		}

		private void DrawLineNumbers(object? sender, PaintEventArgs e)
		{
			if (!_code.IsHandleCreated || _code.TextLength == 0) return;
			int line = _code.GetLineFromCharIndex(_code.GetCharIndexFromPosition(Point.Empty));
			int selected = _positions.Count > 0 ? _code.GetLineFromCharIndex(_positions[_hitIndex]) : -1;
			using var font = new Font(_code.Font.FontFamily, _code.Font.Size * _code.ZoomFactor);
			for (; ; line++)
			{
				int index = _code.GetFirstCharIndexFromLine(line);
				if (index < 0) break;
				int y = _code.GetPositionFromCharIndex(index).Y;
				if (y >= _numbers.Height) break;
				TextRenderer.DrawText(e.Graphics, (line + 1).ToString(), font,
					new Rectangle(0, y, _numbers.Width - LogicalToDeviceUnits(12), font.Height + 2),
					line == selected ? C.Accent : C.Faint, TextFormatFlags.NoPadding | TextFormatFlags.Right);
			}
		}

		private void DrawFinding(object? sender, DrawItemEventArgs e)
		{
			if (e.Index < 0 || e.Index >= _list.Items.Count) return;
			string hint = (string)_list.Items[e.Index];
			bool selected = e.State.HasFlag(DrawItemState.Selected);
			var rect = e.Bounds;
			e.Graphics.FillRectangle(C.CardBrush, rect);
			if (selected)
			{
				using var bg = new SolidBrush(C.NavActive);
				using var path = C.RoundRect(Rectangle.Inflate(rect, 0, -2), 5);
				e.Graphics.FillPath(bg, path);
			}
			rect.Inflate(-LogicalToDeviceUnits(9), -LogicalToDeviceUnits(4));
			rect.Height /= 2;
			const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
				TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
			using var title = new Font("Segoe UI Semibold", 10);
			using var sub = new Font("Segoe UI", 8.5f);
			TextRenderer.DrawText(e.Graphics, Findings.Token(hint), title, rect, C.T1, flags);
			rect.Y += rect.Height;
			string kind = ModuleRules.IsModule(hint) ? "Модуль" : MacroRules.IsRule(hint) ? "Код"
				: hint.StartsWith("[обфускация]") || hint == ObfDummyLabel ? "Обфускация"
				: hint.Contains('/') || hint.Contains('\\') ? "Класс" : "Строка";
			int count = Source.Count(hint);
			TextRenderer.DrawText(e.Graphics, count == 0 ? "Сведения о файле" : $"{kind}  ·  классов: {count}",
				sub, rect, selected ? C.T1 : C.Faint, flags);
		}

		private void Filter()
		{
			string query = _filter.Box.Text.Trim();
			var filtered = Source.Hints.Where(h => h.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
			_title.Text = $"Совпадения  ·  {filtered.Length}";
			_list.BeginUpdate();
			_list.Items.Clear();
			_list.Items.AddRange(filtered);
			_list.EndUpdate();
			if (filtered.Length > 0) _list.SelectedIndex = 0;
			else { _classes = []; LoadClass(); }
		}

		private void ChangeClass(int delta)
		{
			if (_classes.Length < 2) return;
			_classIndex = (_classIndex + delta + _classes.Length) % _classes.Length;
			LoadClass();
		}

		private async void LoadClass(bool explicitJava = false)
		{
			_loading?.Cancel();
			_positions.Clear();
			_prevHit.Enabled = _nextHit.Enabled = false;
			_prevClass.Enabled = _nextClass.Enabled = _classes.Length > 1;
			_java.Enabled = _bytecode.Enabled = _classes.Length > 0;
			_java.Selected = _preferJava;
			_bytecode.Selected = !_preferJava;
			_code.Clear();
			_status.Text = "";
			string? hint = _list.SelectedItem as string;
			if (hint == null || _classes.Length == 0)
			{
				_class.Text = hint ?? "Ничего не найдено";
				if (hint != null) _code.Text = $"Правило: {hint}\nФайл: {Source.DisplayName}\n\n" +
					(Source.FileReason != null && hint.StartsWith("AutoClicker · ", StringComparison.Ordinal)
						? $"Причина: {Source.FileReason}\n\n{Source.File.FullName}"
						: "Совпадение по имени или структуре архива.\nКонкретной строки кода нет.");
				return;
			}
			string entry = _classes[_classIndex];
			_class.Text = $"{_classIndex + 1} / {_classes.Length}   ·   {entry}";
			_tips.SetToolTip(_class, entry);
			_status.Text = _preferJava ? "Декомпиляция Java…" : "Чтение класса…";
			using var request = new CancellationTokenSource();
			_loading = request;
			var token = request.Token;
			string term = _term = Source.Highlight(hint, entry);
			bool java = _preferJava;
			try
			{
				var bytes = await Task.Run(() => Source.ReadClass(entry, token), token);
				token.ThrowIfCancellationRequested();
				string note = "";
				if (java)
				{
					try
					{
						if (!_javaCache.TryGetValue(entry, out string text))
						{
							text = await Task.Run(() => JavaSource(bytes, explicitJava, token), token);
							token.ThrowIfCancellationRequested();
							if (_javaCache.Count >= 12) _javaCache.Clear();
							if (text.Length < 500_000) _javaCache[entry] = text;
						}
						if (text.Contains(term, StringComparison.OrdinalIgnoreCase) || hint == ObfDummyLabel || hint.StartsWith("[обфускация]") || explicitJava)
						{
							int size = (int)Math.Round(_code.Font.SizeInPoints * 2);
							string rtf = await Task.Run(() => JavaSyntax.Render(NormalizeCode(text), size, token), token);
							token.ThrowIfCancellationRequested();
							Display(new ClassView(text, "Java", "В тексте Java нет совпадения. См. байткод."), rtf);
							return;
						}
						note = "В Java нет совпадения";
					}
					catch (Exception) when (!token.IsCancellationRequested) { note = "Java недоступна"; _preferJava = false; }
				}
				var view = await Task.Run(() => BytecodeView(bytes, term), token);
				token.ThrowIfCancellationRequested();
				_java.Selected = false;
				_bytecode.Selected = true;
				Display(view with { Note = view.Note.Length > 0 ? view.Note : note });
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested) { }
			catch (Exception ex)
			{
				if (!token.IsCancellationRequested) { _status.Text = "Ошибка чтения класса"; _code.Text = ex.Message; }
			}
			finally { if (_loading == request) _loading = null; }
		}

		private static string NormalizeCode(string text) => text.ReplaceLineEndings("\n").Replace('\0', '·');

		private void Display(ClassView view, string? rtf = null)
		{
			_mode = view.Mode;
			_tips.SetToolTip(_status, view.Note);
			if (rtf != null) _code.Rtf = rtf;
			else _code.Text = NormalizeCode(view.Text);
			string text = _code.Text;
			for (int pos = 0; _term.Length > 0 && (pos = text.IndexOf(_term, pos, StringComparison.OrdinalIgnoreCase)) >= 0; pos += _term.Length)
				_positions.Add(pos);
			_hitIndex = 0;
			_prevHit.Enabled = _nextHit.Enabled = _positions.Count > 1;
			if (_positions.Count > 0) Jump(0);
			else _status.Text = $"{_mode}   ·   " + (view.Note.Length > 0 ? view.Note : "Совпадение по структуре класса");
		}

		private void Jump(int delta)
		{
			if (_positions.Count == 0) return;
			if (delta != 0)
			{
				_code.Select(_positions[_hitIndex], _term.Length);
				_code.SelectionBackColor = C.Card;
			}
			_hitIndex = (_hitIndex + delta + _positions.Count) % _positions.Count;
			int pos = _positions[_hitIndex];
			int line = _code.GetLineFromCharIndex(pos);
			_code.Select(pos, _term.Length);
			_code.SelectionBackColor = C.NavActive;
			_code.Select(pos, 0);
			_code.ScrollToCaret();
			const int EM_GETFIRSTVISIBLELINE = 0xCE, EM_LINESCROLL = 0xB6;
			int first = (int)SendMessage(_code.Handle, EM_GETFIRSTVISIBLELINE, 0, 0);
			int middle = _code.ClientSize.Height / (2 * _code.Font.Height);
			SendMessage(_code.Handle, EM_LINESCROLL, 0, line - first - middle);
			_numbers.Invalidate();
			_status.Text = $"{_mode}   ·   Строка {line + 1}   ·   Вхождение {_hitIndex + 1} из {_positions.Count}";
		}
	}
}
