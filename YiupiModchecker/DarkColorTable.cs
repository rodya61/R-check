using System.Drawing;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class DarkColorTable : ProfessionalColorTable
{
	public override Color MenuBorder => C.Border;

	public override Color MenuItemBorder => Color.Transparent;

	public override Color MenuItemSelected => C.NavActive;

	public override Color MenuItemSelectedGradientBegin => C.NavActive;

	public override Color MenuItemSelectedGradientEnd => C.NavActive;

	public override Color ToolStripDropDownBackground => C.Card;

	public override Color ImageMarginGradientBegin => C.Card;

	public override Color ImageMarginGradientMiddle => C.Card;

	public override Color ImageMarginGradientEnd => C.Card;
}
