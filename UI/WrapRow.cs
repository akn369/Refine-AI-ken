using System;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class WrapRow : Panel, IFlex
	{
		public int Gap = 5;

		public int LineGap = -1;

		public WrapRow()
		{
			DoubleBuffered = true;
		}

		public int MeasureHeight(int width)
		{
			return Place(width, apply: false);
		}

		private int Place(int width, bool apply)
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = Theme.Px(Gap);
			int num5 = Theme.Px((LineGap < 0) ? Gap : LineGap);
			foreach (Control control in base.Controls)
			{
				if (Flex.IsShown(control))
				{
					if (num > 0 && num + control.Width > width)
					{
						num = 0;
						num2 += num3 + num5;
						num3 = 0;
					}
					if (apply)
					{
						control.Location = new Point(num, num2);
					}
					num += control.Width + num4;
					num3 = Math.Max(num3, control.Height);
				}
			}
			return num2 + num3;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = Place(base.Width, apply: true);
			if (base.Height != num)
			{
				base.Height = num;
			}
		}
	}
}
