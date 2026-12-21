using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class Card : Panel, IFlex
	{
		public readonly VStack Body = new VStack
		{
			Gap = 9
		};

		public string Num;

		public string Title;

		public string Summary;

		public Image Thumb;

		public bool Collapsible;

		public bool Chevron;

		private bool open;

		private bool allowed = true;

		private bool hover;

		public Control HeadRight;

		private int HeadH => Theme.Px(46f);

		public bool Open
		{
			get
			{
				return open;
			}
			set
			{
				open = value;
				Flex.SetShown(Body, open && allowed);
				Invalidate();
				Relayout();
			}
		}

		public bool Allowed
		{
			get
			{
				return allowed;
			}
			set
			{
				if (allowed != value)
				{
					allowed = value;
					Flex.SetShown(Body, open && allowed);
					Relayout();
				}
			}
		}

		public event Action<Card> Toggled;

		public Card(string num, string title, bool collapsible = true, bool chevron = true, bool opened = true, Control headRight = null)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			Num = num;
			Title = title;
			Collapsible = collapsible;
			Chevron = chevron && collapsible;
			open = opened;
			BackColor = Theme.Surf;
			Body.BackColor = Theme.Surf;
			base.Controls.Add(Body);
			HeadRight = headRight;
			if (headRight != null)
			{
				base.Controls.Add(headRight);
			}
			Flex.SetShown(Body, open);
		}

		private void Relayout()
		{
			if (base.Parent != null)
			{
				base.Parent.PerformLayout();
			}
			PerformLayout();
		}

		public int MeasureHeight(int width)
		{
			int num = HeadH;
			if (Flex.IsShown(Body))
			{
				num += Body.MeasureHeight(width - Theme.Px(28f)) + Theme.Px((Collapsible || Body.Controls.Count > 0) ? 14 : 12);
			}
			return num;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = Theme.Px(14f);
			if (HeadRight != null)
			{
				int num2 = base.Width - num - (Chevron ? Theme.Px(24f) : 0);
				HeadRight.Location = new Point(num2 - HeadRight.Width, (HeadH - HeadRight.Height) / 2);
			}
			if (Flex.IsShown(Body))
			{
				int height = Body.MeasureHeight(base.Width - 2 * num);
				Body.SetBounds(num, HeadH, base.Width - 2 * num, height);
			}
			int num3 = MeasureHeight(base.Width);
			if (base.Height != num3)
			{
				base.Height = num3;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			bool flag = Collapsible && e.Y < HeadH;
			Cursor = (flag ? Cursors.Hand : Cursors.Default);
			if (flag != hover)
			{
				hover = flag;
			}
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			base.OnMouseClick(e);
			if (Collapsible && e.Y < HeadH && e.Button == MouseButtons.Left)
			{
				Open = !Open;
				if (this.Toggled != null)
				{
					this.Toggled(this);
				}
			}
		}

		public void SetSummary(string text, Image thumb = null, bool keepThumb = false)
		{
			Summary = text;
			if (!keepThumb)
			{
				if (Thumb != null && Thumb != thumb)
				{
					Thumb.Dispose();
				}
				Thumb = thumb;
			}
			Invalidate(new Rectangle(0, 0, base.Width, HeadH));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Bg);
			Theme.FillRound(graphics, new RectangleF(0f, 0f, base.Width, base.Height), Theme.Pf(12f), Theme.Surf, Theme.Border);
			int num = Theme.Px(14f);
			Font f = Theme.Head(12f);
			Font f2 = Theme.Head(15f);
			float num2 = num;
			SizeF sizeF = Theme.MeasureHead(graphics, Num, f);
			Theme.HeadText(graphics, Num, f, Theme.Accent, new RectangleF(num2, 0f, sizeF.Width + 4f, HeadH), StringAlignment.Near, StringAlignment.Center, trim: false);
			num2 += sizeF.Width + Theme.Pf(10f);
			SizeF sizeF2 = Theme.MeasureHead(graphics, Title, f2);
			Theme.HeadText(graphics, Title, f2, Theme.Text, new RectangleF(num2, 0f, sizeF2.Width + 6f, HeadH), StringAlignment.Near, StringAlignment.Center, trim: false);
			float num3 = base.Width - num;
			if (Chevron)
			{
				float num4 = Theme.Pf(14f);
				Icons.Draw(graphics, open ? "up" : "down", new RectangleF(num3 - num4, ((float)HeadH - num4) / 2f, num4, num4), Theme.Muted, 2f);
				num3 -= num4 + Theme.Pf(10f);
			}
			if (HeadRight != null)
			{
				num3 = (float)HeadRight.Left - Theme.Pf(10f);
			}
			if (!string.IsNullOrEmpty(Summary))
			{
				Font font = Theme.Body(12f);
				int width = TextRenderer.MeasureText(Summary, font).Width;
				Theme.Draw(graphics, Summary, font, Theme.Muted, new Rectangle((int)(num3 - (float)width), 0, width + 2, HeadH), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
				num3 -= (float)width + Theme.Pf(10f);
			}
			if (Thumb != null)
			{
				float num5 = Theme.Pf(40f);
				float num6 = Theme.Pf(26f);
				RectangleF rectangleF = new RectangleF(num3 - num5, ((float)HeadH - num6) / 2f, num5, num6);
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.DrawImage(Thumb, rectangleF);
				Theme.FillRound(graphics, rectangleF, Theme.Pf(4f), Color.Transparent, Theme.Border);
			}
		}
	}
}
