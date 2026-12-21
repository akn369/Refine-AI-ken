using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class TextBlock : Control, IFlex
	{
		public Color Ink;

		public Color? Dot;

		public bool Head;

		public bool SingleLine;

		public bool Center;

		private float px;

		public Font TFont
		{
			get
			{
				if (!Head)
				{
					return Theme.Body(px);
				}
				return Theme.Head(px);
			}
		}

		private int DotW
		{
			get
			{
				if (!Dot.HasValue)
				{
					return 0;
				}
				return Theme.Px(15f);
			}
		}

		private TextFormatFlags Flags => (TextFormatFlags)(0x800 | (SingleLine ? 32800 : 16) | (Center ? 1 : 0));

		public TextBlock(string text, float px = 12f, Color? ink = null, bool head = false)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, value: true);
			BackColor = Color.Transparent;
			this.px = px;
			Ink = ink ?? Theme.Muted;
			Head = head;
			Text = text;
			base.Height = Theme.Px(px * 1.5f);
		}

		public int MeasureHeight(int width)
		{
			if (Head)
			{
				return Theme.Px(px * 1.35f);
			}
			if (string.IsNullOrEmpty(Text))
			{
				return Theme.Px(px * 1.4f);
			}
			if (SingleLine)
			{
				return TextRenderer.MeasureText("Ag", TFont).Height;
			}
			return TextRenderer.MeasureText(Text, TFont, new Size(Math.Max(20, width - DotW), int.MaxValue), Flags).Height;
		}

		protected override void OnTextChanged(EventArgs e)
		{
			base.OnTextChanged(e);
			Invalidate();
			if (base.Parent != null && MeasureHeight(base.Width) != base.Height)
			{
				base.Parent.PerformLayout();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			if (Dot.HasValue)
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				float num = Theme.Pf(7f);
				float num2 = TextRenderer.MeasureText("Ag", TFont).Height;
				using (SolidBrush brush = new SolidBrush(Dot.Value))
				{
					graphics.FillEllipse(brush, 0f, (num2 - num) / 2f, num, num);
				}
			}
			if (Head)
			{
				Theme.HeadText(graphics, Text, TFont, Ink, new RectangleF(0f, 0f, base.Width, base.Height));
			}
			else
			{
				Theme.Draw(graphics, Text, TFont, Ink, new Rectangle(DotW, 0, base.Width - DotW, base.Height), Flags);
			}
		}
	}
}
