using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class FlatBtn : Button
{
	private bool _over;
	private bool _selected;

	public string Symbol { get; set; } = "";
	public bool Navigation { get; set; }
	public bool Selected
	{
		get => _selected;
		set { _selected = value; Invalidate(); }
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Color Hover { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool Primary { get; set; }

	public bool Segment { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool ChromeButton { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ChromeGlyph Glyph { get; set; }

	public FlatBtn(string text, Color bg, Color fg, Color hover)
	{
		Text = text;
		BackColor = bg;
		ForeColor = fg;
		Hover = hover;
		Cursor = Cursors.Hand;
		Font = new Font("Segoe UI Semibold", 9f);
		base.FlatStyle = FlatStyle.Flat;
		base.FlatAppearance.BorderSize = 0;
		base.FlatAppearance.MouseOverBackColor = bg;
		base.FlatAppearance.MouseDownBackColor = bg;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.DoubleBuffer | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.MouseEnter += delegate
		{
			_over = true;
			Invalidate();
		};
		base.MouseLeave += delegate
		{
			_over = false;
			Invalidate();
		};
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		// Opaque WinForms buttons skip OnPaintBackground and can reuse another control's buffer.
		C.PaintParentBackground(graphics, this);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (Width < 4 || Height < 4) return;
		var rectangle = new Rectangle(0, 0, Width - 1, Height - 1);
		using var path = C.RoundRect(rectangle, LogicalToDeviceUnits(Segment ? 3 : 5));
		bool hover = _over && Enabled;
		bool outline = !(Primary || Navigation || ChromeButton || Segment);
		Color ink = Selected ? Color.White : ForeColor;
		Color fill = Selected ? C.NavActive : hover ? Hover : Color.Transparent;
		if (Primary && Enabled)
		{
			ink = C.Bg;
			fill = hover ? Color.White : C.T1;
		}
		if (!Enabled) ink = Selected ? C.T2 : Color.FromArgb(116, 111, 114);
		if (fill.A != 0)
		{
			using var brush = new SolidBrush(fill);
			graphics.FillPath(brush, path);
		}
		bool focus = Focused && ShowFocusCues;
		if (outline || focus)
		{
			using var pen = new Pen(focus ? C.Accent : Enabled ? C.Outline : C.Border);
			graphics.DrawPath(pen, path);
		}
		if (ChromeButton && Glyph != ChromeGlyph.None)
		{
			DrawChromeGlyph(graphics, ClientRectangle, Glyph, ink);
			return;
		}
		const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
			TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
		var textBounds = ClientRectangle;
		if (Symbol.Length > 0)
		{
			using var icon = new Font("Segoe MDL2 Assets", Navigation ? 11 : 10);
			int iconWidth = LogicalToDeviceUnits(18);
			int gap = LogicalToDeviceUnits(Navigation ? 10 : 7);
			int left = LogicalToDeviceUnits(10);
			if (!Navigation)
			{
				int width = TextRenderer.MeasureText(graphics, Text, Font, Size.Empty,
					TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
				left = System.Math.Max(LogicalToDeviceUnits(6), (Width - width - iconWidth - gap) / 2);
			}
			TextRenderer.DrawText(graphics, Symbol, icon, new Rectangle(left, 0, iconWidth, Height), ink, flags | TextFormatFlags.HorizontalCenter);
			textBounds.X = left + iconWidth + gap;
			textBounds.Width = Width - textBounds.X - LogicalToDeviceUnits(6);
		}
		if (textBounds.Width > 0)
			TextRenderer.DrawText(graphics, Text, Font, textBounds, ink, Symbol.Length == 0 ? flags | TextFormatFlags.HorizontalCenter : flags);
	}

	private void DrawChromeGlyph(Graphics g, Rectangle rc, ChromeGlyph glyph, Color fg)
	{
		int num = rc.Width / 2;
		int num2 = rc.Height / 2;
		int radius = LogicalToDeviceUnits(5);
		using Pen pen = new Pen(fg, DeviceDpi / 96f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round,
			LineJoin = LineJoin.Round
		};
		switch (glyph)
		{
		case ChromeGlyph.Minimize:
			g.DrawLine(pen, num - radius, num2 + radius - 1, num + radius, num2 + radius - 1);
			break;
		case ChromeGlyph.Maximize:
			g.DrawRectangle(pen, num - radius, num2 - radius, radius * 2, radius * 2);
			break;
		case ChromeGlyph.Close:
			g.DrawLine(pen, num - radius, num2 - radius, num + radius, num2 + radius);
			g.DrawLine(pen, num + radius, num2 - radius, num - radius, num2 + radius);
			break;
		}
	}
}
