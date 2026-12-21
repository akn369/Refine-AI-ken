using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public static class Flex
	{
		private static readonly ConditionalWeakTable<Control, object> hidden = new ConditionalWeakTable<Control, object>();

		public static bool IsShown(Control c)
		{
			object value;
			return !hidden.TryGetValue(c, out value);
		}

		public static void SetShown(Control c, bool on)
		{
			hidden.Remove(c);
			if (!on)
			{
				hidden.Add(c, true);
			}
			c.Visible = on;
			if (c.Parent != null)
			{
				c.Parent.PerformLayout();
			}
		}

		public static int HeightOf(Control c, int width)
		{
			if (!(c is IFlex flex))
			{
				return c.Height;
			}
			return flex.MeasureHeight(width);
		}
	}
}
