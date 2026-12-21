using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class InputBox : Panel, IFlex
	{
		public readonly TextBox Box;

		private bool focused;

		public bool AccentBorder;

		public string Placeholder
		{
			set
			{
				try
				{
					if (IsWindows)
					{
						SendMessage(Box.Handle, 5377, (IntPtr)1, value ?? "");
					}
				}
				catch (Exception)
				{
				}
			}
		}

		private static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

		public override string Text
		{
			get
			{
				return Box.Text;
			}
			set
			{
				Box.Text = value ?? "";
			}
		}

		public new bool Enabled
		{
			get
			{
				return Box.Enabled;
			}
			set
			{
				Box.Enabled = value;
				Box.ForeColor = (value ? Theme.Text : Theme.Off);
				Invalidate();
			}
		}

		public InputBox(string placeholder = "", bool password = false, Font font = null)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			BackColor = Theme.Bg;
			Box = new TextBox
			{
				BorderStyle = BorderStyle.None,
				BackColor = Theme.Bg,
				ForeColor = Theme.Text,
				Font = (font ?? Theme.Body()),
				UseSystemPasswordChar = password
			};
			base.Controls.Add(Box);
			base.Height = Theme.Px(34f);
			Box.GotFocus += delegate
			{
				focused = true;
				Invalidate();
			};
			Box.LostFocus += delegate
			{
				focused = false;
				Invalidate();
			};
			Box.EnabledChanged += delegate
			{
				Box.BackColor = Theme.Bg;
				Invalidate();
			};
			Placeholder = placeholder;
			Cursor = Cursors.IBeam;
			base.Click += delegate
			{
				Box.Focus();
			};
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

		public int MeasureHeight(int width)
		{
			return base.Height;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);
			int num = Theme.Px(10f);
			Box.SetBounds(num, (base.Height - Box.PreferredHeight) / 2, Math.Max(10, base.Width - 2 * num), Box.PreferredHeight);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Surf);
			Color value = ((AccentBorder || focused) ? Theme.Accent : (Box.Enabled ? Theme.Border2 : Theme.Border));
			Theme.FillRound(e.Graphics, new RectangleF(0f, 0f, base.Width, base.Height), Theme.Pf(8f), Theme.Bg, value);
		}

		protected override void OnParentBackColorChanged(EventArgs e)
		{
			base.OnParentBackColorChanged(e);
			BackColor = Theme.Bg;
			Invalidate();
		}
	}
}
