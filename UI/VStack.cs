using System;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class VStack : Panel, IFlex
	{
		public int Gap = 9;

		public Padding Pad;

		private bool busy;

		public VStack()
		{
			DoubleBuffered = true;
		}

		public int MeasureHeight(int width)
		{
			int num = 0;
			int num2 = 0;
			int width2 = width - Theme.Px(Pad.Horizontal);
			foreach (Control control in base.Controls)
			{
				if (Flex.IsShown(control))
				{
					num += Flex.HeightOf(control, width2);
					num2++;
				}
			}
			return num + Math.Max(0, num2 - 1) * Theme.Px(Gap) + Theme.Px(Pad.Vertical);
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			if (busy)
			{
				return;
			}
			busy = true;
			try
			{
				int num = Theme.Px(Pad.Top);
				int x = Theme.Px(Pad.Left);
				int width = base.Width - Theme.Px(Pad.Horizontal);
				foreach (Control control in base.Controls)
				{
					if (Flex.IsShown(control))
					{
						int num2 = Flex.HeightOf(control, width);
						control.SetBounds(x, num, width, num2);
						num += num2 + Theme.Px(Gap);
					}
				}
				int num3 = MeasureHeight(base.Width);
				if (base.Height != num3)
				{
					base.Height = num3;
				}
			}
			finally
			{
				busy = false;
			}
		}
	}
}
