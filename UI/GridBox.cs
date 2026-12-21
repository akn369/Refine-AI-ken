using System;
using System.Linq;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class GridBox : Panel, IFlex
	{
		public int Columns = 4;

		public int Gap = 6;

		public int RowHeight = 62;

		public int RowGap = -1;

		private int Rows => (base.Controls.Cast<Control>().Count((Control c) => Flex.IsShown(c)) + Columns - 1) / Columns;

		private int RG => Theme.Px((RowGap < 0) ? Gap : RowGap);

		public GridBox()
		{
			DoubleBuffered = true;
		}

		public int MeasureHeight(int width)
		{
			int rows = Rows;
			return rows * Theme.Px(RowHeight) + Math.Max(0, rows - 1) * RG;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = MeasureHeight(base.Width);
			if (base.Height != num)
			{
				base.Height = num;
				return;
			}
			float num2 = (float)(base.Width - (Columns - 1) * Theme.Px(Gap)) / (float)Columns;
			int num3 = 0;
			foreach (Control control in base.Controls)
			{
				if (Flex.IsShown(control))
				{
					int num4 = num3 % Columns;
					int num5 = num3 / Columns;
					control.SetBounds((int)((float)num4 * (num2 + (float)Theme.Px(Gap))), num5 * (Theme.Px(RowHeight) + RG), (int)num2, Theme.Px(RowHeight));
					num3++;
				}
			}
		}
	}
}
