using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class StateIcon : Control
	{
		private string state = "";

		private readonly Timer timer = new Timer
		{
			Interval = 33
		};

		private readonly Stopwatch sw = Stopwatch.StartNew();

		public float RunPeriod = 1.4f;

		public bool Quiet;

		public string State
		{
			get
			{
				return state;
			}
			set
			{
				if (!(state == value))
				{
					state = value ?? "";
					sw.Restart();
					timer.Enabled = state == "queue" || state == "run";
					Invalidate();
				}
			}
		}

		public StateIcon(int size = 18)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, value: true);
			BackColor = Color.Transparent;
			base.Size = new Size(Theme.Px(size), Theme.Px(size));
			timer.Tick += delegate
			{
				Invalidate();
			};
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				timer.Dispose();
			}
			base.Dispose(disposing);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			if (state.Length != 0)
			{
				float num = (float)sw.Elapsed.TotalSeconds;
				float angle = ((state == "queue") ? (num / 2.4f * 360f % 360f) : (num / RunPeriod * 360f % 360f));
				Icons.Face(e.Graphics, new RectangleF(0f, 0f, base.Width, base.Height), state, angle, Quiet);
			}
		}
	}
}
