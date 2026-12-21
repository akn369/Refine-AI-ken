using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class HistoryList : Control
	{
		public class Item
		{
			public Dictionary<string, object> Rec;

			public Image Thumb;

			public string Title;

			public string Meta;
		}

		public readonly List<Item> Items = new List<Item>();

		private int sel = -1;

		private int hover = -1;

		private int offset;

		private int RowH => Theme.Px(74f);

		private int Gap => Theme.Px(8f);

		public int Selected
		{
			get
			{
				return sel;
			}
			set
			{
				int obj = (sel = Math.Max(-1, Math.Min(Items.Count - 1, value)));
				EnsureVisible();
				Invalidate();
				if (this.SelectedChanged != null)
				{
					this.SelectedChanged(obj);
				}
			}
		}

		private int Max => Math.Max(0, Items.Count * (RowH + Gap) - Gap - base.Height);

		public event Action<int> SelectedChanged;

		public HistoryList()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.UserPaint, value: true);
			BackColor = Theme.Bg;
		}

		public void SetItems(IEnumerable<Item> items)
		{
			foreach (Item item in Items)
			{
				if (item.Thumb != null)
				{
					item.Thumb.Dispose();
				}
			}
			Items.Clear();
			Items.AddRange(items);
			offset = 0;
			sel = -1;
			Invalidate();
		}

		private void EnsureVisible()
		{
			if (sel >= 0)
			{
				int num = sel * (RowH + Gap);
				if (num < offset)
				{
					offset = num;
				}
				else if (num + RowH > offset + base.Height)
				{
					offset = num + RowH - base.Height;
				}
				offset = Math.Max(0, Math.Min(offset, Max));
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(BackColor);
			int num = base.Width - Theme.Px(8f);
			for (int i = 0; i < Items.Count; i++)
			{
				int num2 = i * (RowH + Gap) - offset;
				if (num2 + RowH >= 0 && num2 <= base.Height)
				{
					Item item = Items[i];
					RectangleF r = new RectangleF(0f, num2, num, RowH);
					Theme.FillRound(graphics, r, Theme.Pf(10f), (i == sel) ? Theme.HistOn : Theme.Surf, (i == sel) ? Theme.Accent : ((i == hover) ? Theme.Border3 : Theme.Border));
					float num3 = Theme.Pf(96f);
					float height = Theme.Pf(60f);
					float num4 = Theme.Pf(7f);
					if (item.Thumb != null)
					{
						graphics.DrawImage(item.Thumb, new RectangleF(num4, (float)num2 + num4, num3, height));
					}
					else
					{
						Theme.FillRound(graphics, new RectangleF(num4, (float)num2 + num4, num3, height), Theme.Pf(6f), Theme.Bg);
					}
					int num5 = (int)(num4 + num3 + Theme.Pf(10f));
					int width = num - num5 - Theme.Px(8f);
					Font f = Theme.Body(12f, semi: true);
					Font font = Theme.Body(12f);
					int height2 = TextRenderer.MeasureText("Ag", font).Height;
					int num6 = num2 + (RowH - height2 * 2 - Theme.Px(2f)) / 2;
					Theme.Draw(graphics, item.Title, f, Theme.Text, new Rectangle(num5, num6, width, height2), TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
					Theme.Draw(graphics, item.Meta, font, Theme.Muted, new Rectangle(num5, num6 + height2 + Theme.Px(2f), width, height2), TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
				}
			}
			if (Max > 0)
			{
				float num7 = Math.Max(Theme.Pf(30f), (float)(base.Height * base.Height) / (float)(Max + base.Height));
				float num8 = ((float)base.Height - num7) * (float)offset / (float)Max;
				Theme.FillRound(graphics, new RectangleF((float)base.Width - Theme.Pf(5f), num8 + 2f, Theme.Pf(4f), num7 - 4f), Theme.Pf(2f), Theme.Border2);
			}
			if (Items.Count == 0)
			{
				Theme.Draw(graphics, "Todavía no hay generaciones.", Theme.Body(12f), Theme.Muted, base.ClientRectangle, TextFormatFlags.HorizontalCenter);
			}
		}

		private int Hit(Point p)
		{
			int num = (p.Y + offset) / (RowH + Gap);
			int num2 = (p.Y + offset) % (RowH + Gap);
			if (num < 0 || num >= Items.Count || num2 >= RowH)
			{
				return -1;
			}
			return num;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			int num = Hit(e.Location);
			if (num != hover)
			{
				hover = num;
				Cursor = ((num >= 0) ? Cursors.Hand : Cursors.Default);
				Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			hover = -1;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Focus();
			int num = Hit(e.Location);
			if (num >= 0)
			{
				Selected = num;
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			offset = Math.Max(0, Math.Min(Max, offset - Math.Sign(e.Delta) * Theme.Px(60f)));
			Invalidate();
		}

		protected override bool IsInputKey(Keys k)
		{
			if (k != Keys.Up && k != Keys.Down)
			{
				return base.IsInputKey(k);
			}
			return true;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Down)
			{
				Selected = sel + 1;
			}
			else if (e.KeyCode == Keys.Up)
			{
				Selected = Math.Max(0, sel - 1);
			}
		}
	}
}
