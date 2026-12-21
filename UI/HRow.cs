using System;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class HRow : Panel, IFlex
	{
		public int Gap = 8;

		public Control Grow;

		public int MinHeight;

		public HRow(params Control[] items)
		{
			DoubleBuffered = true;
			foreach (Control value in items)
			{
				base.Controls.Add(value);
			}
		}

		public int MeasureHeight(int width)
		{
			int num = MinHeight;
			int num2 = 0;
			int num3 = 0;
			foreach (Control control3 in base.Controls)
			{
				if (Flex.IsShown(control3) && control3 != Grow)
				{
					num2 += control3.Width;
					num3++;
				}
			}
			if (Grow != null && Flex.IsShown(Grow))
			{
				num3++;
			}
			int width2 = Math.Max(10, width - num2 - Math.Max(0, num3 - 1) * Theme.Px(Gap));
			foreach (Control control4 in base.Controls)
			{
				if (Flex.IsShown(control4))
				{
					num = Math.Max(num, (control4 == Grow) ? Flex.HeightOf(control4, width2) : control4.Height);
				}
			}
			return num;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = MeasureHeight(base.Width);
			if (base.Height != num)
			{
				base.Height = num;
				return;
			}
			int num2 = 0;
			int num3 = 0;
			foreach (Control control3 in base.Controls)
			{
				if (Flex.IsShown(control3) && control3 != Grow)
				{
					num2 += control3.Width;
					num3++;
				}
			}
			if (Grow != null && Flex.IsShown(Grow))
			{
				num3++;
			}
			int num4 = Math.Max(10, base.Width - num2 - Math.Max(0, num3 - 1) * Theme.Px(Gap));
			int num5 = 0;
			foreach (Control control4 in base.Controls)
			{
				if (Flex.IsShown(control4))
				{
					int num6 = ((control4 == Grow) ? num4 : control4.Width);
					int num7 = ((control4 == Grow) ? Flex.HeightOf(control4, num4) : control4.Height);
					control4.SetBounds(num5, (num - num7) / 2, num6, num7);
					num5 += num6 + Theme.Px(Gap);
				}
			}
		}
	}
}
