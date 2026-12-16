using System.Drawing;
using System.Windows.Forms;

namespace YiupiModchecker;

internal sealed class GlowHScrollBar : GlowScrollBarBase
{
	private int _thumbPos;

	private int _thumbLen = 40;

	protected override int Bar => 0;

	protected override int WmScroll => 276;

	protected override bool Vertical => false;

	protected override int TrackSize => base.Width;

	protected override int ThumbPos => _thumbPos;

	protected override int ThumbLength => _thumbLen;

	public GlowHScrollBar(Control target)
		: base(target)
	{
		base.Height = 10;
		Dock = DockStyle.Bottom;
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
		return new Rectangle(2 + thumbPos, base.Height - 8, thumbLen, 6);
	}
}
