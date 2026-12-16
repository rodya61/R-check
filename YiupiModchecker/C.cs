using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal static class C
{
	public static readonly Color Bg = Color.FromArgb(10, 9, 10);
	public static readonly Color TopBar = Bg;
	public static readonly Color Card = Color.FromArgb(21, 20, 21);
	public static readonly Color Border = Color.FromArgb(41, 38, 40);
	public static readonly Color Outline = Color.FromArgb(65, 60, 63);
	public static readonly Color Input = Bg;
	public static readonly Color NavActive = Color.FromArgb(118, 24, 53);
	public static readonly Color NavHover = Color.FromArgb(32, 29, 31);
	public static readonly Color HeaderBg = NavHover;
	public static readonly Color RowAlt = Color.FromArgb(26, 24, 25);

	public static readonly SolidBrush CardBrush = new SolidBrush(Card);

	public static readonly SolidBrush RowAltBrush = new SolidBrush(RowAlt);

	public static readonly SolidBrush HeaderBgBrush = new SolidBrush(HeaderBg);

	public static readonly Color CodeBg = Card;
	public static readonly Color CodePanel = NavHover;
	public static readonly Color Burgundy = Color.FromArgb(163, 40, 74);
	public static readonly Color Accent = Color.FromArgb(222, 115, 145);
	public static readonly Color AccHov = Color.FromArgb(243, 163, 185);
	public static readonly Color Title = Color.FromArgb(238, 238, 238);
	public static readonly Color T1 = Title;
	public static readonly Color T2 = Color.FromArgb(190, 185, 188);
	public static readonly Color Faint = Color.FromArgb(160, 153, 157);
	public static readonly Color Green = Accent;
	public static readonly Color Red = Color.FromArgb(231, 152, 135);
	public static readonly Color Orange = Color.FromArgb(223, 186, 119);
	public static readonly Color Blocked = Color.FromArgb(244, 127, 127);
	public static readonly Color Soft = Color.FromArgb(152, 183, 199);

	public static void PaintBackdrop(Graphics g, Control control) => g.Clear(ResolveBg(control));

	public static void PaintParentBackground(Graphics g, Control control) => g.Clear(ResolveBg(control.Parent));

	public static Color ResolveBg(Control? ctrl)
	{
		while (ctrl != null)
		{
			if (ctrl is CardPanel card) return card.Fill;
			if (ctrl.BackColor.A > 0 && ctrl.BackColor != Color.Transparent)
			{
				return ctrl.BackColor;
			}
			ctrl = ctrl.Parent;
		}
		return Bg;
	}

	public static void FillListViewGap(Graphics g, ListView lv, Rectangle rowBounds, Color bg)
	{
		int num = 0;
		foreach (ColumnHeader column in lv.Columns)
		{
			num += column.Width;
		}
		int num2 = lv.ClientSize.Width - num;
		if (num2 > 0)
		{
			if (bg == Card)
			{
				g.FillRectangle(CardBrush, num, rowBounds.Y, num2, rowBounds.Height);
			}
			else if (bg == HeaderBg)
			{
				g.FillRectangle(HeaderBgBrush, num, rowBounds.Y, num2, rowBounds.Height);
			}
			else if (bg == RowAlt)
			{
				g.FillRectangle(RowAltBrush, num, rowBounds.Y, num2, rowBounds.Height);
			}
			else
			{
				g.FillRectangle(new SolidBrush(bg), num, rowBounds.Y, num2, rowBounds.Height);
			}
		}
	}

	public static int ColumnTotalWidth(ListView lv)
	{
		int num = 0;
		foreach (ColumnHeader column in lv.Columns)
		{
			num += column.Width;
		}
		return num;
	}

	public static void DrawTracked(Graphics g, string text, Font font, Color color, PointF at, float tracking)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		using SolidBrush brush = new SolidBrush(color);
		StringFormat genericTypographic = StringFormat.GenericTypographic;
		float num = at.X;
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (c == ' ')
			{
				num += font.Size * 0.55f + tracking;
				continue;
			}
			string text2 = c.ToString();
			g.DrawString(text2, font, brush, num, at.Y, genericTypographic);
			num += g.MeasureString(text2, font, PointF.Empty, genericTypographic).Width + tracking;
		}
	}

	public static float TrackedWidth(Graphics g, string text, Font font, float tracking)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0f;
		}
		StringFormat genericTypographic = StringFormat.GenericTypographic;
		float num = 0f;
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			num += ((c == ' ') ? (font.Size * 0.55f + tracking) : (g.MeasureString(c.ToString(), font, PointF.Empty, genericTypographic).Width + tracking));
		}
		return num;
	}

	public static GraphicsPath RoundRect(Rectangle r, int rad)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		if (r.Width <= 1 || r.Height <= 1)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		int num = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
		graphicsPath.StartFigure();
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}
}
