using System.Drawing;
using System.Windows.Forms;

namespace YiupiModchecker;

internal sealed class GlowVScrollBar : GlowScrollBarBase
{
	private int _thumbPos;

	private int _thumbLen = 40;

	protected override int Bar => 1;

	protected override int WmScroll => 277;

	protected override bool Vertical => true;

	protected override int TrackSize => base.Height;

	protected override int ThumbPos => _thumbPos;

	protected override int ThumbLength => _thumbLen;

	public GlowVScrollBar(Control target)
		: base(target)
	{
		base.Width = 10;
		Dock = DockStyle.Right;
	}

	protected override void SetThumbPos(int pos)
	{
		_thumbPos = pos;
	}

	protected override void SetThumbLength(int len)
	{
		_thumbLen = len;
	}

	protected override Rectangle ThumbRect(int trackLen, int thumbLen, int thumbPos)
	{
		return new Rectangle(base.Width - 8, 2 + thumbPos, 6, thumbLen);
	}
}
