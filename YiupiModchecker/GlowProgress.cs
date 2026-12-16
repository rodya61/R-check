using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class GlowProgress : Panel
{
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int Value { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int Maximum { get; set; } = 100;

	public GlowProgress()
	{
		DoubleBuffered = true;
		base.Height = 8;
		BackColor = Color.Transparent;
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		C.PaintParentBackground(e.Graphics, this);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		using (GraphicsPath path = C.RoundRect(new Rectangle(0, 0, base.Width, base.Height), 4))
		{
			using SolidBrush brush = new SolidBrush(C.Border);
			graphics.FillPath(brush, path);
		}
		int num = ((Maximum > 0) ? Math.Max(0, Math.Min(base.Width, Value * base.Width / Maximum)) : 0);
		if (num <= 2)
		{
			return;
		}
		Rectangle rectangle = new Rectangle(0, 0, num, base.Height);
		using GraphicsPath path2 = C.RoundRect(rectangle, 4);
		using SolidBrush brush2 = new SolidBrush(C.Burgundy);
		graphics.FillPath(brush2, path2);
	}
}
