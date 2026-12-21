using System;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class BigCompareForm : Form
	{
		public BigCompareForm(Image before, Image after, string title, string mode)
		{
			Text = "Comparar · " + title;
			base.ShowInTaskbar = false;
			base.AutoScaleMode = AutoScaleMode.None;
			BackColor = Theme.Viewer;
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			base.Size = new Size((int)((double)workingArea.Width * 0.86), (int)((double)workingArea.Height * 0.88));
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Padding = new Padding(Theme.Px(18f));
			CompareView compareView = new CompareView
			{
				Dock = DockStyle.Fill,
				Mode = (mode ?? "compare")
			};
			compareView.SetImages((before != null) ? new Bitmap(before) : null, (after != null) ? new Bitmap(after) : null);
			Lbl value = new Lbl("Arrastra la barra para comparar la imagen base (izquierda) con el render (derecha) · Esc para cerrar", 12f, Theme.Muted)
			{
				Dock = DockStyle.Bottom,
				AutoSize = false,
				Height = Theme.Px(26f),
				TextAlign = ContentAlignment.MiddleLeft
			};
			base.Controls.Add(compareView);
			base.Controls.Add(value);
			base.KeyPreview = true;
			base.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					Close();
				}
			};
			try
			{
				base.WindowState = FormWindowState.Maximized;
			}
			catch (Exception)
			{
			}
		}
	}
}
