using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class FlatBtn : Control
	{
		public BtnKind Kind;

		public string Icon;

		public float IconSize = 18f;

		private bool hover;

		private bool down;

		private bool check;

		private bool busy;

		public bool Checkable;

		public object Value;

		public bool Checked
		{
			get
			{
				return check;
			}
			set
			{
				if (check != value)
				{
					check = value;
					Invalidate();
					if (this.CheckedChanged != null)
					{
						this.CheckedChanged(this);
					}
				}
			}
		}

		public bool Busy
		{
			get
			{
				return busy;
			}
			set
			{
				busy = value;
				Invalidate();
			}
		}

		public Font BtnFont
		{
			get
			{
				switch (Kind)
				{
				case BtnKind.Primary:
					return Theme.Body((base.Height >= Theme.Px(44f)) ? 15 : 13, semi: true);
				case BtnKind.Res:
					return Theme.Head(14f);
				case BtnKind.Pill:
				case BtnKind.VPill:
				case BtnKind.Tab:
					return Theme.Body(12f, semi: true);
				case BtnKind.Tile:
					return Theme.Body(12f, semi: true);
				case BtnKind.Ghost:
				case BtnKind.GhostRound:
				case BtnKind.Chip:
					return Theme.Body(12f);
				default:
					return Theme.Body();
				}
			}
		}

		public event Action<FlatBtn> CheckedChanged;

		public FlatBtn(BtnKind kind, string text = "", string icon = null)
		{
			Kind = kind;
			Text = text;
			Icon = icon;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, value: true);
			Cursor = Cursors.Hand;
			base.TabStop = true;
			AutoFit();
		}

		public void PerformClick()
		{
			OnClick(EventArgs.Empty);
		}

		protected override void OnTextChanged(EventArgs e)
		{
			base.OnTextChanged(e);
			Invalidate();
		}

		public void AutoFit()
		{
			int num = ((Text.Length > 0) ? TextRenderer.MeasureText(Text, BtnFont).Width : 0);
			switch (Kind)
			{
			case BtnKind.Pill:
				base.Size = new Size(num + Theme.Px(16f), Theme.Px(26f));
				break;
			case BtnKind.VPill:
				base.Size = new Size(num + Theme.Px(22f), Theme.Px(30f));
				break;
			case BtnKind.Tab:
				base.Size = new Size(num + Theme.Px(22f), Theme.Px(34f));
				break;
			case BtnKind.Chip:
				base.Size = new Size(num + Theme.Px(16f), Theme.Px(28f));
				break;
			case BtnKind.Ghost:
			case BtnKind.GhostRound:
				base.Size = new Size(num + Theme.Px(16f), Theme.Px(28f));
				break;
			case BtnKind.Secondary:
				base.Size = new Size(num + Theme.Px(22f), Theme.Px(36f));
				break;
			case BtnKind.Round:
				base.Size = new Size(Theme.Px(38f), Theme.Px(38f));
				break;
			case BtnKind.Square:
				base.Size = new Size(Theme.Px(28f), Theme.Px(28f));
				break;
			case BtnKind.Close:
				base.Size = new Size(Theme.Px(22f), Theme.Px(22f));
				break;
			case BtnKind.Link:
				base.Size = new Size(num + Theme.Px(2f), Theme.Px(20f));
				break;
			case BtnKind.Primary:
				base.Size = new Size(Math.Max(base.Width, num + Theme.Px(30f)), Theme.Px(48f));
				break;
			case BtnKind.Res:
				base.Size = new Size(Theme.Px(60f), Theme.Px(32f));
				break;
			case BtnKind.Tile:
				base.Size = new Size(Theme.Px(70f), Theme.Px(62f));
				break;
			}
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			hover = true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			hover = false;
			down = false;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				down = true;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			down = false;
			Invalidate();
		}

		protected override void OnEnabledChanged(EventArgs e)
		{
			base.OnEnabledChanged(e);
			Cursor = (base.Enabled ? Cursors.Hand : Cursors.Default);
			Invalidate();
		}

		protected override void OnClick(EventArgs e)
		{
			if (base.Enabled)
			{
				if (Checkable)
				{
					Checked = !Checked || Value != null;
				}
				base.OnClick(e);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
			{
				OnClick(EventArgs.Empty);
				e.Handled = true;
			}
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			RectangleF r = new RectangleF(0f, 0f, base.Width, base.Height);
			bool enabled = base.Enabled;
			Color fill = Color.Transparent;
			Color value = Color.Transparent;
			Color color = Theme.Text;
			Color c = Theme.Text;
			float rad = Theme.Pf(8f);
			switch (Kind)
			{
			case BtnKind.Primary:
				fill = ((!enabled) ? Hex("#2A2C33") : (busy ? Theme.Ghost : (down ? Theme.AccentDown : (hover ? Theme.AccentHover : Theme.Accent))));
				value = (busy ? Theme.Border3 : Color.Transparent);
				color = ((!enabled) ? Theme.Dim : (busy ? Theme.Text : Theme.Bg));
				rad = Theme.Pf((base.Height >= Theme.Px(44f)) ? 12 : 10);
				break;
			case BtnKind.Secondary:
				fill = Theme.Surf2;
				value = ((hover && enabled) ? Theme.Border3 : Theme.Border2);
				color = (enabled ? Theme.Text : Theme.Off);
				break;
			case BtnKind.Ghost:
				fill = Theme.Ghost;
				value = ((hover && enabled) ? Theme.Border3 : Theme.Border2);
				color = (enabled ? Theme.Text : Theme.Off);
				rad = Theme.Pf(6f);
				break;
			case BtnKind.GhostRound:
				fill = Theme.Bg;
				value = ((hover && enabled) ? Theme.Border3 : Theme.Border2);
				color = (enabled ? Theme.Text : Theme.Off);
				rad = (float)base.Height / 2f;
				break;
			case BtnKind.Pill:
			case BtnKind.VPill:
			case BtnKind.Tab:
				rad = (float)base.Height / 2f;
				if (check)
				{
					fill = Theme.Text;
					color = Theme.Bg;
				}
				else
				{
					fill = ((hover && enabled && Kind == BtnKind.Tab) ? Theme.Surf2 : Color.Transparent);
					color = ((!enabled) ? Theme.Off : (hover ? Theme.Text : Theme.Soft));
				}
				c = color;
				break;
			case BtnKind.Chip:
				rad = (float)base.Height / 2f;
				fill = (check ? Theme.TileOn : Theme.Bg);
				value = (check ? Theme.Accent : (hover ? Theme.Border3 : Theme.Border));
				color = (check ? Theme.ChipInk : Theme.Soft);
				break;
			case BtnKind.Tile:
			{
				rad = Theme.Pf(10f);
				bool flag = check && enabled;
				fill = (flag ? Theme.TileOn : Theme.Bg);
				value = (flag ? Theme.Accent : ((hover && enabled) ? Theme.Border3 : Theme.Border));
				color = (enabled ? Theme.Text : Theme.Off);
				c = ((!enabled) ? Theme.Off : (flag ? Theme.Accent : Theme.Soft));
				break;
			}
			case BtnKind.Res:
				rad = Theme.Pf(7f);
				fill = (check ? Theme.Text : Color.Transparent);
				color = (check ? Theme.Bg : Theme.Soft);
				break;
			case BtnKind.Round:
				rad = (float)base.Height / 2f;
				fill = ((hover && enabled) ? Theme.Surf2 : Theme.Surf);
				value = ((hover && enabled) ? Theme.Border3 : Theme.Border);
				c = (enabled ? Theme.Text : Theme.Off);
				break;
			case BtnKind.Square:
				rad = Theme.Pf(6f);
				fill = Theme.Ghost;
				value = (((hover || check) && enabled) ? Theme.Border3 : Theme.Border2);
				c = ((!enabled) ? Theme.Off : (check ? Theme.Accent : Theme.Soft));
				break;
			case BtnKind.Link:
				color = ((!enabled) ? Theme.Off : (hover ? Theme.ChipInk : Theme.LinkInk));
				break;
			case BtnKind.Close:
				c = (hover ? Color.White : Hex("#E6C2C2"));
				break;
			}
			if (fill.A > 0 || value.A > 0)
			{
				Theme.FillRound(graphics, r, rad, fill, (value.A > 0) ? new Color?(value) : ((Color?)null));
			}
			if (Focused && ShowFocusCues && Kind != BtnKind.Link)
			{
				Theme.FillRound(graphics, new RectangleF(1f, 1f, base.Width - 2, base.Height - 2), rad, Color.Transparent, Color.FromArgb(120, Theme.Accent));
			}
			if (Kind == BtnKind.Tile)
			{
				float num = Theme.Pf(20f);
				Icons.Draw(graphics, Icon, new RectangleF(((float)base.Width - num) / 2f, (float)base.Height / 2f - num - Theme.Pf(1f), num, num), c);
				Theme.Draw(graphics, Text, BtnFont, color, new Rectangle(0, base.Height / 2 + Theme.Px(3f), base.Width, Theme.Px(18f)), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter);
			}
			else if (Icon != null && Text.Length == 0)
			{
				float num2 = Theme.Pf(IconSize);
				Icons.Draw(graphics, Icon, new RectangleF(((float)base.Width - num2) / 2f, ((float)base.Height - num2) / 2f, num2, num2), c, (Kind == BtnKind.Close) ? 2f : 1.6f);
			}
			else if (Kind == BtnKind.Res)
			{
				Theme.HeadText(graphics, Text, BtnFont, color, r, StringAlignment.Center);
			}
			else
			{
				TextFormatFlags flags = (TextFormatFlags)(0x8024 | ((Kind != BtnKind.Link) ? 1 : 0));
				Theme.Draw(graphics, Text, BtnFont, color, base.ClientRectangle, flags);
			}
		}

		private static Color Hex(string h)
		{
			return Theme.Hex(h);
		}
	}
}
