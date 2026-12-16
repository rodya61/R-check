using System;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class CapsLabel : Label
{
	public float Tracking { get; set; } = 1.6f;

	public CapsLabel(string text, Color fg, float size = 7.5f)
	{
		Text = (text ?? "").ToUpperInvariant();
		ForeColor = fg;
		BackColor = Color.Transparent;
		Font = new Font("Segoe UI", size, FontStyle.Bold);
		AutoSize = false;
	}

	protected override void OnTextChanged(EventArgs e)
	{
		string text = (Text ?? "").ToUpperInvariant();
		if (Text != text)
		{
			Text = text;
			return;
		}
		base.OnTextChanged(e);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		C.DrawTracked(e.Graphics, Text, Font, ForeColor, new PointF(base.Padding.Left, (float)(base.Height - Font.Height) / 2f), Tracking);
	}
}
