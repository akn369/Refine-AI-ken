using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using AIken.Refine.UI;

namespace AIken.Refine.ArchicadApp
{
	public class SnipForm : Form
	{
		private readonly Bitmap shot;

		private readonly Bitmap dim;

		private readonly Point origin;

		private Point start;

		private Point end;

		private bool dragging;

		private bool has;

		public const string Hint = "Arrastra sobre la vista de Archicad  ·  Enter: pantalla completa  ·  Esc: cancelar";

		private Rectangle lastPaint;

		private bool scripted;

		public Rectangle Selection { get; private set; }

		private Rectangle Rect
		{
			get
			{
				int x = Math.Min(start.X, end.X);
				int y = Math.Min(start.Y, end.Y);
				Rectangle result = new Rectangle(x, y, Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
				result.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
				return result;
			}
		}

		public SnipForm(Bitmap screen, Rectangle bounds)
		{
			shot = screen;
			origin = bounds.Location;
			dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(dim))
			{
				graphics.DrawImage(shot, 0, 0, shot.Width, shot.Height);
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(150, 8, 9, 12)))
				{
					graphics.FillRectangle(brush, 0, 0, shot.Width, shot.Height);
				}
			}
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = bounds;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			base.KeyPreview = true;
			Cursor = Cursors.Cross;
			Text = "Refine AI.ken · recorte";
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, value: true);
		}

		public static Bitmap GrabScreen(out Rectangle bounds)
		{
			bounds = SystemInformation.VirtualScreen;
			Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
				return bitmap;
			}
		}

		private void Repaint()
		{
			Rectangle rect = Rect;
			rect.Inflate(Theme.Px(4f), Theme.Px(4f));
			Rectangle b = LabelRect(Rect);
			b.Inflate(Theme.Px(2f), Theme.Px(2f));
			Rectangle rectangle = Rectangle.Union(rect, b);
			Invalidate(lastPaint.IsEmpty ? rectangle : Rectangle.Union(lastPaint, rectangle));
			lastPaint = rectangle;
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Activate();
			Focus();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Right)
			{
				Cancel();
			}
			else if (e.Button == MouseButtons.Left)
			{
				start = (end = e.Location);
				dragging = true;
				has = true;
				Repaint();
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (dragging && (!scripted || e.Delta == 7))
			{
				end = e.Location;
				Repaint();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (dragging && e.Button == MouseButtons.Left)
			{
				dragging = false;
				end = e.Location;
				Rectangle rect = Rect;
				if (rect.Width >= Theme.Px(24f) && rect.Height >= Theme.Px(24f))
				{
					Selection = rect;
					base.DialogResult = DialogResult.OK;
					Close();
				}
				else
				{
					has = false;
					Invalidate();
				}
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Cancel();
			}
			else if (e.KeyCode == Keys.Enter)
			{
				Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
				bounds.Offset(-origin.X, -origin.Y);
				bounds.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
				Selection = bounds;
				base.DialogResult = DialogResult.OK;
				Close();
			}
		}

		private void Cancel()
		{
			base.DialogResult = DialogResult.Cancel;
			Close();
		}

		private Rectangle LabelRect(Rectangle r)
		{
			Font font = Theme.Body(12f, semi: true);
			Size size = TextRenderer.MeasureText($"{r.Width} × {r.Height}", font);
			int width = size.Width + Theme.Px(16f);
			int num = size.Height + Theme.Px(8f);
			int left = r.Left;
			int num2 = r.Top - num - Theme.Px(6f);
			if (num2 < 0)
			{
				num2 = r.Top + Theme.Px(6f);
			}
			return new Rectangle(left, num2, width, num);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			Rectangle clipRectangle = e.ClipRectangle;
			graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
			graphics.DrawImage(dim, clipRectangle, clipRectangle, GraphicsUnit.Pixel);
			if (has)
			{
				Rectangle rect = Rect;
				Rectangle rectangle = Rectangle.Intersect(rect, clipRectangle);
				if (!rectangle.IsEmpty)
				{
					graphics.DrawImage(shot, rectangle, rectangle, GraphicsUnit.Pixel);
				}
				using (Pen pen = new Pen(Theme.Accent, Theme.Pf(2f)))
				{
					graphics.DrawRectangle(pen, rect.X, rect.Y, Math.Max(0, rect.Width - 1), Math.Max(0, rect.Height - 1));
				}
				Rectangle rectangle2 = LabelRect(rect);
				Theme.FillRound(graphics, rectangle2, Theme.Pf(6f), Theme.Accent);
				Theme.Draw(graphics, $"{rect.Width} × {rect.Height}", Theme.Body(12f, semi: true), Theme.Bg, rectangle2, TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
			}
			Rectangle bounds = Screen.PrimaryScreen.Bounds;
			bounds.Offset(-origin.X, -origin.Y);
			Font font = Theme.Body();
			Size size = TextRenderer.MeasureText("Arrastra sobre la vista de Archicad  ·  Enter: pantalla completa  ·  Esc: cancelar", font);
			Rectangle rectangle3 = new Rectangle(bounds.Left + (bounds.Width - size.Width) / 2 - Theme.Px(18f), bounds.Top + Theme.Px(22f), size.Width + Theme.Px(36f), size.Height + Theme.Px(16f));
			if (rectangle3.IntersectsWith(clipRectangle) && (!dragging || !rectangle3.IntersectsWith(Rect)))
			{
				Theme.FillRound(graphics, rectangle3, (float)rectangle3.Height / 2f, Theme.Surf, Theme.Border3);
				Theme.Draw(graphics, "Arrastra sobre la vista de Archicad  ·  Enter: pantalla completa  ·  Esc: cancelar", font, Theme.Text, rectangle3, TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
			}
		}

		public Bitmap Crop()
		{
			Rectangle selection = Selection;
			Bitmap bitmap = new Bitmap(selection.Width, selection.Height, PixelFormat.Format24bppRgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImage(shot, new Rectangle(0, 0, selection.Width, selection.Height), selection, GraphicsUnit.Pixel);
				return bitmap;
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				dim.Dispose();
			}
			base.Dispose(disposing);
		}

		public void TestDrag(Point a, Point b, bool release)
		{
			scripted = true;
			OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, a.X, a.Y, 0));
			OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, b.X, b.Y, 7));
			if (release)
			{
				OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, b.X, b.Y, 0));
			}
		}
	}
}
