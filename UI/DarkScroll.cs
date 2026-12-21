using System;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class DarkScroll : Control
	{
		public readonly VStack Content;

		private int offset;

		private bool dragging;

		private int dragY;

		private int dragOff;

		private int Max => Math.Max(0, Content.Height - base.Height);

		private RectangleF Thumb
		{
			get
			{
				if (Content.Height <= base.Height)
				{
					return RectangleF.Empty;
				}
				float num = Math.Max(Theme.Pf(30f), (float)(base.Height * base.Height) / (float)Content.Height);
				float num2 = ((float)base.Height - num) * (float)offset / (float)Math.Max(1, Max);
				return new RectangleF((float)base.Width - Theme.Pf(6f), num2 + 2f, Theme.Pf(4f), num - 4f);
			}
		}

		public DarkScroll(VStack content)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			Content = content;
			base.Controls.Add(content);
			content.SizeChanged += delegate
			{
				Clamp();
				Invalidate();
			};
			Util.HookWheel(content, OnChildWheel);
		}

		private void Clamp()
		{
			offset = Math.Max(0, Math.Min(offset, Max));
			Content.Top = -offset;
		}

		public void ScrollTo(int y)
		{
			offset = y;
			Clamp();
			Invalidate();
		}

		private void OnChildWheel(object s, MouseEventArgs e)
		{
			HandledMouseEventArgs e2 = e as HandledMouseEventArgs;
			if ((e2 == null || !e2.Handled) && (!(s is TextBox) || !((TextBox)s).Multiline))
			{
				ScrollTo(offset - Math.Sign(e.Delta) * Theme.Px(60f));
				if (e2 != null)
				{
					e2.Handled = true;
				}
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			ScrollTo(offset - Math.Sign(e.Delta) * Theme.Px(60f));
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int width = base.Width - Theme.Px(8f);
			int height = Content.MeasureHeight(width);
			Content.SetBounds(0, -offset, width, height);
			Clamp();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			RectangleF thumb = Thumb;
			if (!thumb.IsEmpty)
			{
				Theme.FillRound(e.Graphics, thumb, thumb.Width / 2f, dragging ? Theme.Border3 : Theme.Border2);
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			RectangleF thumb = Thumb;
			if (!thumb.IsEmpty && e.X >= base.Width - Theme.Px(10f))
			{
				dragging = true;
				dragY = e.Y;
				dragOff = offset;
				if ((float)e.Y < thumb.Top || (float)e.Y > thumb.Bottom)
				{
					ScrollTo((int)((float)(Max * e.Y) / (float)base.Height));
					dragOff = offset;
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (dragging)
			{
				RectangleF thumb = Thumb;
				float num = (float)base.Height - thumb.Height;
				if (num > 0f)
				{
					ScrollTo(dragOff + (int)((float)((e.Y - dragY) * Max) / num));
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			dragging = false;
			Invalidate();
		}

		public void ScrollToEnd()
		{
			ScrollTo(1073741823);
		}
	}
}
