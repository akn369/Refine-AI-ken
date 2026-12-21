using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using AIken.Refine.UI;

namespace AIken.Refine.ArchicadApp
{
	public static class Program
	{
		private const string MutexName = "Local\\RefineAIken_Archicad";

		private const string EventName = "Local\\RefineAIken_Archicad_Show";

		private static string PortFile => Path.Combine(Refine.ConfigDir, "archicad_port.txt");

		public static int ParsePort(string[] args)
		{
			for (int i = 0; i < args.Length - 1; i++)
			{
				if (args[i] == "--port" && int.TryParse(args[i + 1], out var result) && result > 0 && result < 65536)
				{
					return result;
				}
			}
			return 0;
		}

		[STAThread]
		private static int Main(string[] args)
		{
			int num = ParsePort(args);
			bool createdNew;
			using (Mutex obj = new Mutex(initiallyOwned: true, "Local\\RefineAIken_Archicad", out createdNew))
			{
				if (!createdNew)
				{
					try
					{
						if (num > 0)
						{
							File.WriteAllText(PortFile, num.ToString());
						}
					}
					catch (Exception)
					{
					}
					try
					{
						using (EventWaitHandle eventWaitHandle = EventWaitHandle.OpenExisting("Local\\RefineAIken_Archicad_Show"))
						{
							eventWaitHandle.Set();
						}
					}
					catch (Exception)
					{
					}
					return 0;
				}
				SetDpiAware();
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(defaultValue: false);
				Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
				{
					Report(e.Exception);
				};
				AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
				{
					Report(e.ExceptionObject as Exception);
				};
				try
				{
					if (File.Exists(PortFile))
					{
						File.Delete(PortFile);
					}
				}
				catch (Exception)
				{
				}
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				ArchicadHost host = new ArchicadHost(num);
				PanelForm form = new PanelForm(host);
				host.Window = form;
				EventWaitHandle ev = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Local\\RefineAIken_Archicad_Show");
				try
				{
					Thread thread = new Thread((ThreadStart)delegate
					{
						while (true)
						{
							ev.WaitOne();
							if (form.IsDisposed)
							{
								break;
							}
							try
							{
								form.BeginInvoke((Action)delegate
								{
									BringUp(form, host);
								});
							}
							catch (Exception)
							{
								break;
							}
						}
					});
					thread.IsBackground = true;
					thread.Name = "RefineAIken show";
					thread.Start();
					form.Shown += delegate
					{
						host.Refresh(force: true);
					};
					Application.Run(form);
				}
				finally
				{
					if (ev != null)
					{
						((IDisposable)ev).Dispose();
					}
				}
				GC.KeepAlive(obj);
			}
			return 0;
		}

		private static void BringUp(Form form, ArchicadHost host)
		{
			try
			{
				if (File.Exists(PortFile))
				{
					if (int.TryParse(File.ReadAllText(PortFile).Trim(), out var result))
					{
						host.UsePort(result);
					}
					File.Delete(PortFile);
				}
			}
			catch (Exception)
			{
			}
			if (!form.Visible)
			{
				form.Show();
			}
			if (form.WindowState == FormWindowState.Minimized)
			{
				form.WindowState = FormWindowState.Normal;
			}
			form.TopMost = true;
			form.TopMost = false;
			form.Activate();
			host.Refresh(force: true);
		}

		private static void Report(Exception e)
		{
			if (e == null)
			{
				return;
			}
			try
			{
				Refine.LogEvent("Error no controlado: " + e);
			}
			catch (Exception)
			{
			}
			try
			{
				MessageBox.Show("Algo salió mal en Refine AI.ken:\n" + e.Message + "\n\nDetalle en .refine_ai_ken\\registro.txt", "Refine AI.ken", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			}
			catch (Exception)
			{
			}
		}

		[DllImport("user32.dll")]
		private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

		[DllImport("user32.dll")]
		private static extern bool SetProcessDPIAware();

		private static void SetDpiAware()
		{
			try
			{
				if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
				{
					return;
				}
			}
			catch (Exception)
			{
			}
			try
			{
				SetProcessDPIAware();
			}
			catch (Exception)
			{
			}
		}
	}
}
