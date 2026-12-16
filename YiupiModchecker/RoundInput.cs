using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class RoundInput : Panel
{
	public readonly TextBox Box;

	public RoundInput()
	{
		DoubleBuffered = true;
		BackColor = C.Input;
		Box = new TextBox
		{
			BackColor = C.Input,
			ForeColor = C.T1,
			Margin = new Padding(10, 0, 10, 0),
			BorderStyle = BorderStyle.None,
			Font = new Font("Segoe UI", 9.5f)
		};
		base.Controls.Add(Box);
		base.Resize += delegate
		{
			CenterBox();
		};
		Box.FontChanged += delegate
		{
			CenterBox();
		};
		Box.GotFocus += delegate
		{
			Invalidate();
		};
		Box.LostFocus += delegate
		{
			Invalidate();
		};
	}

	private void CenterBox()
	{
		int y = (base.Height - Box.Height) / 2;
		Box.SetBounds(Box.Margin.Left, y, Math.Max(1, Width - Box.Margin.Horizontal), Box.Height);
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		C.PaintParentBackground(e.Graphics, this);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (Width < 3 || Height < 3) return;
		using GraphicsPath path = C.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 5);
		using (SolidBrush brush = new SolidBrush(BackColor))
		{
			graphics.FillPath(brush, path);
		}
		using Pen pen = new Pen(Box.Focused ? C.Burgundy : C.Outline);
		graphics.DrawPath(pen, path);
		base.OnPaint(e);
	}

}
