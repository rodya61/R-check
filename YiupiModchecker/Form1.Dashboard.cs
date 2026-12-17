using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace YiupiModchecker;

public partial class Form1
{
	private readonly RoundInput _search = new();
	private readonly FlatBtn _report = new("Отчёт", C.Input, C.T1, C.NavHover) { Symbol = "\uE896" };
	private readonly FlatBtn _onlineMode = new("С базами", C.Input, C.T2, C.NavHover) { Segment = true, Selected = true };
	private readonly FlatBtn _localMode = new("Локально", C.Input, C.T2, C.NavHover) { Segment = true };
	private readonly List<Panel> _cards = new();
	private string? _category;
	private string _hintHeading = "";
	private string _hintMessage = "";
	private bool _dragging;

	private void DrawFolder(Graphics g, int x, int y, int size, Color ink)
	{
		var state = g.Save();
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.TranslateTransform(x, y);
		g.ScaleTransform(size / 16f, size / 16f);
		using var pen = new Pen(ink, size > Px(16) ? 0.9f : 1.2f) { LineJoin = LineJoin.Round };
		g.DrawPolygon(pen, new Point[] { new(1, 2), new(6, 2), new(8, 4), new(15, 4), new(15, 14), new(1, 14) });
		g.DrawLine(pen, 1, 6, 15, 6);
		g.Restore(state);
	}

	private void ConfigureDashboard(CardPanel host, ToolTip tips)
	{
		_emptyHint.Paint += (_, e) =>
		{
			var bounds = _emptyHint.ClientRectangle;
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			bounds.Inflate(-Px(12), -Px(10));
			if (bounds.Width < 30 || bounds.Height < 30) return;
			if (_dragging)
			{
				using var frame = C.RoundRect(bounds, 5);
				using var border = new Pen(C.Accent) { DashPattern = [4, 4] };
				g.DrawPath(border, frame);
			}
			int art = bounds.Height >= Px(96) ? Px(42) : 0;
			int top = (_emptyHint.Height - art - Px(46)) / 2;
			using var heading = new Font("Segoe UI Semibold", 11f);
			using var detail = new Font("Segoe UI", 9.5f);
			const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
			if (art > 0)
			{
				using var icon = new Font("Segoe MDL2 Assets", 20f);
				if (_dragging || (_scan == null && _resultSections.Count == 0))
					DrawFolder(g, (_emptyHint.Width - Px(30)) / 2, top, Px(30), _dragging ? C.Accent : C.Faint);
				else
					TextRenderer.DrawText(g, _scan != null ? "\uE9D9" : "\uE721", icon, new Rectangle(0, top, _emptyHint.Width, art), C.Faint, flags);
			}
			TextRenderer.DrawText(g, _dragging ? "Отпустите здесь" : _hintHeading, heading,
				new Rectangle(Px(24), top + art, _emptyHint.Width - Px(48), Px(23)), C.Title, flags);
			TextRenderer.DrawText(g, _hintMessage, detail, new Rectangle(Px(24), top + art + Px(25), _emptyHint.Width - Px(48), Px(21)), C.Faint, flags);
		};
		_emptyHint.Resize += (_, _) => _emptyHint.Invalidate();
		_emptyHint.Click += (_, _) =>
		{
			if (_scan != null) return;
			if (_resultSections.Count == 0) _btnBrowse.PerformClick();
			else { ResetFilters(); RefreshResultList(); }
		};
		var bar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = C.Card };
		var title = new Label
		{
			Text = "Результаты", Font = new Font("Segoe UI Semibold", 11f), ForeColor = C.Title,
			TextAlign = ContentAlignment.MiddleLeft, AutoSize = false, Bounds = new Rectangle(10, 14, 135, 36)
		};
		bar.Paint += (_, e) =>
		{
			using var pen = new Pen(C.Border);
			e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
		};
		_search.Box.PlaceholderText = "Поиск по результатам  ·  Ctrl+F";
		_search.Box.AccessibleName = "Поиск по результатам";
		_search.Box.Margin = new Padding(33, 0, 10, 0);
		_search.Paint += (_, e) =>
		{
			using var font = new Font("Segoe MDL2 Assets", 10);
			TextRenderer.DrawText(e.Graphics, "\uE721", font, new Point(Px(8), Px(10)), C.Faint);
		};
		_search.Box.TextChanged += (_, _) => { if (_resultSections.Count > 0) RefreshResultList(); };
		_report.Click += (_, _) => SaveReport();
		bar.Controls.AddRange([title, _search, _report, _btnClear]);
		bar.Resize += (_, _) =>
		{
			_btnClear.SetBounds(bar.Width - Px(120), Px(15), Px(108), Px(34));
			_report.SetBounds(_btnClear.Left - Px(98), Px(15), Px(90), Px(34));
			int width = Math.Clamp(_report.Left - Px(155), Px(100), Px(265));
			_search.SetBounds(_report.Left - width - Px(8), Px(15), width, Px(34));
		};
		host.Controls.Add(bar);
		_resultsLv.SmallImageList = new ImageList { ImageSize = new Size(1, Px(30)) };
		_resultsLv.DpiChangedAfterParent += (_, _) => _resultsLv.SmallImageList.ImageSize = new Size(1, Px(30));
		_resultsLv.Disposed += (_, _) => _resultsLv.SmallImageList?.Dispose();
		void SetMode(bool offline)
		{
			_offline = _localMode.Selected = offline;
			_onlineMode.Selected = !offline;
			if (_pb.Value == 0 && !_onlyLoadedMods)
				_pbLbl.Text = offline ? "Без сетевых запросов" : "Готово к проверке";
		}
		_onlineMode.Click += (_, _) => SetMode(false);
		_localMode.Click += (_, _) => SetMode(true);
		tips.SetToolTip(_onlineMode, "Сверять отпечатки файлов с онлайн-базами");
		tips.SetToolTip(_localMode, "Проверять по локальным правилам и кешу без сетевых запросов");
		tips.SetToolTip(_btnPC, "Проверить все доступные диски");
		tips.SetToolTip(_report, "Сохранить все результаты, включая скрытые фильтром");
		tips.SetToolTip(_btnClear, "Очистить результаты и фильтры");
		foreach (var card in _cards)
			tips.SetToolTip(card, "Нажмите для фильтрации, ещё раз — для сброса");
		_pathBox.Box.KeyDown += (_, e) =>
		{
			if (e.KeyCode != Keys.Enter) return;
			e.SuppressKeyPress = true;
			if (_scan == null) _btnScan.PerformClick();
		};
		var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "mods");
		if (Directory.Exists(defaultPath)) _pathBox.Box.Text = defaultPath;
		AllowDrop = true;
		DragEnter += (_, e) =>
		{
			if (!_pathBox.Visible || _scan != null || e.Data?.GetData(DataFormats.FileDrop) is not string[] paths
				|| paths.Length != 1 || !(Directory.Exists(paths[0]) || IsScanFile(paths[0]))) return;
			e.Effect = DragDropEffects.Copy;
			_dragging = true;
			_emptyHint.Invalidate();
		};
		DragLeave += (_, _) => { _dragging = false; _emptyHint.Invalidate(); };
		DragDrop += (_, e) =>
		{
			if (_dragging && e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
			{
				_pathBox.Box.Text = paths[0];
				_btnScan.Focus();
			}
			_dragging = false;
			_emptyHint.Invalidate();
		};
		ClearOutput();
		SetBtns(true);
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (keyData == Keys.Escape && _scan != null) { _scan.Cancel(); return true; }
		if (_pathBox?.Visible == true)
		{
			if (keyData == (Keys.Control | Keys.F)) { _search.Box.Focus(); _search.Box.SelectAll(); return true; }
			if (keyData == Keys.Escape) { ResetFilters(); RefreshResultList(); return true; }
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}

	private void ResetFilters()
	{
		_category = null;
		_search.Box.Clear();
		foreach (var card in _cards) card.Invalidate();
	}

	private void ShowHint(string heading, string message)
	{
		_hintHeading = heading;
		_hintMessage = message;
		_emptyHint.Visible = true;
		_emptyHint.Invalidate();
	}

	private Panel MakeCard(string label, Color accent, out Label numLbl)
	{
		var (id, detail) = _cards.Count switch
		{
			0 => ("verified", "Хеш найден в базе"),
			1 => ("unknown", "Без подтверждения"),
			2 => ("cheats", "Признаки читов"),
			_ => ("blocked", "В чёрном списке")
		};
		var card = new CardPanel { Cursor = Cursors.Hand, AccessibleName = label };
		var count = numLbl = new Label { Visible = false, Text = "0" };
		card.Controls.Add(count);
		count.TextChanged += (_, _) => card.Invalidate();
		card.MouseEnter += (_, _) => { if (_scan == null && _resultSections.Count > 0) card.Fill = C.NavHover; card.Invalidate(); };
		card.MouseLeave += (_, _) => { card.Fill = C.Card; card.Invalidate(); };
		card.Click += (_, _) =>
		{
			if (_scan != null || _resultSections.Count == 0) return;
			_category = _category == id ? null : id;
			if (_category != null && _resultSections.Find(s => s.Id == id) is { } section)
				section.Collapsed = false;
			foreach (var item in _cards) item.Invalidate();
			RefreshResultList();
		};
		card.Paint += (_, e) =>
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (_category == id)
			{
				using var border = new Pen(accent);
				using var path = C.RoundRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), card.Radius);
				g.DrawPath(border, path);
			}
			using var number = new Font("Segoe UI Semibold", 21f);
			using var caption = new Font("Segoe UI", 9.5f);
			using var note = new Font("Segoe UI", 8.5f);
			TextRenderer.DrawText(g, label, caption, new Point(Px(15), Px(13)), C.T2);
			TextRenderer.DrawText(g, count.Text, number, new Point(Px(12), Px(31)), count.Text == "0" ? C.Title : accent);
			TextRenderer.DrawText(g, detail, note, new Point(Px(15), Px(74)), C.Faint);
		};
		_cards.Add(card);
		return card;
	}

	private (Backdrop Group, FlatBtn Scan, FlatBtn Compare, FlatBtn Code, FlatBtn Settings) BuildNavigation(Backdrop topBar)
	{
		var group = new Backdrop { Dock = DockStyle.Left, Width = 200 };
		EnableFormDrag(group, this);
		FlatBtn Tab(string name, string icon, int y)
		{
			var button = new FlatBtn(name, C.Input, C.T2, C.Card)
			{
				Bounds = new Rectangle(12, y, 176, 36), Symbol = icon, Navigation = true,
				Font = new Font("Segoe UI Semibold", 9.5f), AccessibleName = name
			};
			group.Controls.Add(button);
			return button;
		}
		var scan = Tab("Проверка модов", "\uE9D9", 110);
		var code = Tab("Байткод", "\uE943", 150);
		var compare = Tab("Сравнение JAR", "\uE8B1", 190);
		var settings = Tab("Настройки", "\uE713", group.Height - 94);
		settings.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
		scan.Selected = true;
		using var stream = typeof(Form1).Assembly.GetManifestResourceStream("mark.png");
		using var image = Image.FromStream(stream);
		var mark = new Bitmap(image);
		group.Disposed += (_, _) => mark.Dispose();
		group.Paint += (_, e) =>
		{
			var g = e.Graphics;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			g.DrawImage(mark, new Rectangle(Px(21), Px(26), Px(30), Px(30)));
			using var font = new Font("Segoe UI Semibold", 13.5f);
			using var small = new Font("Segoe UI", 8.5f);
			TextRenderer.DrawText(g, "R-check", font, new Point(Px(58), Px(18)), C.Title);
			TextRenderer.DrawText(g, "Minecraft", small, new Point(Px(60), Px(43)), C.Faint);
			TextRenderer.DrawText(g, "Инструменты", small, new Point(Px(20), Px(85)), C.Faint);
			using var pen = new Pen(C.Border);
			g.DrawLine(pen, group.Width - 1, 0, group.Width - 1, group.Height);
			g.DrawLine(pen, Px(20), group.Height - Px(46), group.Width - Px(21), group.Height - Px(46));
			TextRenderer.DrawText(g, "Версия", small, new Point(Px(18), group.Height - Px(32)), C.Faint);
			TextRenderer.DrawText(g, AppVersion, small, new Rectangle(Px(94), group.Height - Px(32), Px(88), Px(20)), C.Faint, TextFormatFlags.Right);
		};
		topBar.Paint += (_, e) =>
		{
			using var pen = new Pen(C.Border);
			using var small = new Font("Segoe UI", 9f);
			using var icon = new Font("Segoe MDL2 Assets", 10.5f);
			e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
			TextRenderer.DrawText(e.Graphics, "\uE7F4", icon, new Point(Px(25), Px(19)), C.Faint);
			TextRenderer.DrawText(e.Graphics, "Этот компьютер", small, new Point(Px(49), Px(18)), C.T2);
			e.Graphics.DrawLine(pen, Px(156), Px(20), Px(156), Px(33));
			TextRenderer.DrawText(e.Graphics, "Windows x64", small, new Point(Px(168), Px(18)), C.Faint);
		};
		return (group, scan, compare, code, settings);
	}

	private Panel BuildModeSelector()
	{
		var modes = new Backdrop { Size = new Size(188, 36), AccessibleName = "Режим проверки" };
		modes.Paint += (_, e) =>
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using var path = C.RoundRect(new Rectangle(0, 0, modes.Width - 1, modes.Height - 1), 5);
			using var pen = new Pen(C.Outline);
			e.Graphics.DrawPath(pen, path);
		};
		_onlineMode.SetBounds(3, 3, 90, 30);
		_localMode.SetBounds(95, 3, 90, 30);
		modes.Controls.AddRange([_onlineMode, _localMode]);
		return modes;
	}
}
