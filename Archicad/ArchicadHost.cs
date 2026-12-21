using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AIken.Refine.UI;

namespace AIken.Refine.ArchicadApp
{
	public class ArchicadHost : IHost, IHostUi
	{
		public enum Link
		{
			Searching,
			None,
			NoTapir,
			OldTapir,
			Ready
		}

		private class Probe
		{
			public Link State;

			public int Port;

			public int Version;

			public int Count;

			public string Tapir;

			public string Name = "";

			public string Dir = "";
		}

		public Form Window;

		public Func<Bitmap> FakeScreen;

		public Action<SnipForm> OnSnip;

		private readonly SynchronizationContext ui;

		private int preferredPort;

		private volatile bool probing;

		private bool again;

		private DateTime lastProbe = DateTime.MinValue;

		private string projectName = "";

		private string projectDir = "";

		public Link State { get; private set; }

		public int Port { get; private set; }

		public int ArchicadVersion { get; private set; }

		public string TapirVersion { get; private set; }

		public int OpenCount { get; private set; }

		public string HostName => "Archicad";

		public bool CanCapture => true;

		public string ProjectDir => projectDir;

		public string ProjectName => projectName;

		public string UiKey => "ui_archicad";

		public string CaptureFile => "archicad_capture.png";

		public string ViewLabel => "Ventana 3D de Archicad";

		public string ViewSummary => "Vista de Archicad";

		public string CaptureTip
		{
			get
			{
				if (State != Link.Ready)
				{
					return "Recortar la vista de Archicad en pantalla (no gasta créditos)";
				}
				return "Capturar la ventana 3D de Archicad (no gasta créditos)";
			}
		}

		public string NoCaptureText => "Abre Archicad para capturar la vista.";

		public bool Standalone => true;

		public CaptureOption[] Options => new CaptureOption[2]
		{
			new CaptureOption("go3d", "Pasar a la ventana 3D", "Si estás en planta, sección o un plano, cambia a la ventana 3D antes de capturar (la deja abierta)"),
			new CaptureOption("snip", "Recortar de la pantalla", "Elige con el ratón la zona de la pantalla a capturar, en vez de guardar la ventana 3D", def: false)
		};

		public string Note
		{
			get
			{
				string text = ((ArchicadVersion > 0) ? ("Archicad " + ArchicadVersion) : "Archicad");
				if (OpenCount > 1)
				{
					text = text + " (puerto " + Port + ")";
				}
				switch (State)
				{
				case Link.Searching:
					return "Buscando Archicad…";
				case Link.None:
					return "Archicad no detectado: la cámara recorta la pantalla.";
				case Link.NoTapir:
					return text + " sin Tapir: la cámara recorta la pantalla.";
				case Link.OldTapir:
					return text + " · Tapir " + TapirVersion + ": actualízalo para capturar la ventana 3D sola.";
				default:
					return text + " · Tapir " + TapirVersion + " · captura automática de la ventana 3D.";
				}
			}
		}

		public Color NoteDot
		{
			get
			{
				switch (State)
				{
				case Link.Ready:
					return Theme.Green;
				case Link.NoTapir:
				case Link.OldTapir:
					return Theme.Amber;
				default:
					return Theme.Dim;
				}
			}
		}

		public string NoteLink
		{
			get
			{
				switch (State)
				{
				case Link.None:
					return "Reintentar";
				case Link.NoTapir:
					return "Instalar Tapir";
				case Link.OldTapir:
					return "Actualizar";
				default:
					return null;
				}
			}
		}

		public event Action StateChanged;

		public ArchicadHost(int port)
		{
			preferredPort = port;
			ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
			State = Link.Searching;
		}

		public bool OptionEnabled(string key)
		{
			return State == Link.Ready;
		}

		public void NoteLinkClicked()
		{
			if (State == Link.NoTapir || State == Link.OldTapir)
			{
				Util.Open("https://github.com/ENZYME-APD/tapir-archicad-automation/releases/latest");
			}
			Refresh(force: true);
		}

		public void Refresh()
		{
			Refresh(force: false);
		}

		public void Refresh(bool force)
		{
			if (probing)
			{
				if (force)
				{
					again = true;
				}
			}
			else
			{
				if (!force && (DateTime.Now - lastProbe).TotalSeconds < 3.0)
				{
					return;
				}
				probing = true;
				Task.Run(delegate
				{
					Probe r;
					try
					{
						r = DoProbe();
					}
					catch (Exception)
					{
						r = null;
					}
					ui.Post(delegate
					{
						if (r != null)
						{
							Apply(r);
						}
						probing = false;
						lastProbe = DateTime.Now;
						if (again)
						{
							again = false;
							Refresh(force: true);
						}
					}, null);
				});
			}
		}

		public void UsePort(int port)
		{
			if (port > 0)
			{
				preferredPort = port;
				Refresh(force: true);
			}
		}

		private Probe DoProbe()
		{
			Probe probe = new Probe
			{
				State = Link.None
			};
			List<int> list = new List<int>();
			if (preferredPort > 0 && AcApi.IsAlive(preferredPort, 1500))
			{
				list.Add(preferredPort);
			}
			else if (Port > 0 && AcApi.IsAlive(Port, 1500))
			{
				list.Add(Port);
			}
			List<int> list2 = AcApi.Scan();
			probe.Count = list2.Count;
			foreach (int item in list2)
			{
				if (!list.Contains(item))
				{
					list.Add(item);
				}
			}
			if (list.Count == 0)
			{
				probe.Name = TitleProjectName();
				return probe;
			}
			probe.Port = list[0];
			try
			{
				Dictionary<string, object> dictionary = AcApi.Call(probe.Port, "API.GetProductInfo", null, 3000);
				probe.Version = Refine.ParseInt(dictionary.ContainsKey("version") ? dictionary["version"] : null).GetValueOrDefault();
			}
			catch (AcException)
			{
			}
			try
			{
				Dictionary<string, object> cfg = AcApi.Tapir(probe.Port, "GetAddOnVersion", null, 3000);
				probe.Tapir = Refine.Str(cfg, "version");
			}
			catch (AcException ex2)
			{
				if (ex2.Connection)
				{
					return Busy(probe);
				}
				probe.Tapir = null;
			}
			if (string.IsNullOrEmpty(probe.Tapir))
			{
				probe.State = Link.NoTapir;
				probe.Name = TitleProjectName();
				return probe;
			}
			probe.State = ((AcApi.CompareVersions(probe.Tapir, "1.7.2") >= 0) ? Link.Ready : Link.OldTapir);
			try
			{
				Dictionary<string, object> dictionary2 = AcApi.Tapir(probe.Port, "GetProjectInfo", null, 3000);
				bool num = dictionary2.ContainsKey("isUntitled") && dictionary2["isUntitled"] is bool && (bool)dictionary2["isUntitled"];
				bool flag = dictionary2.ContainsKey("isTeamwork") && dictionary2["isTeamwork"] is bool && (bool)dictionary2["isTeamwork"];
				if (!num)
				{
					probe.Name = Refine.Str(dictionary2, "projectName");
					string text = Refine.Str(dictionary2, "projectPath");
					if (!flag && text.Length > 0)
					{
						string text2 = (File.Exists(text) ? Path.GetDirectoryName(text) : (Directory.Exists(text) ? text : ""));
						probe.Dir = text2 ?? "";
					}
				}
				probe.Name = StripExt(probe.Name);
			}
			catch (AcException ex3)
			{
				if (ex3.Connection)
				{
					return Busy(probe);
				}
				probe.Name = TitleProjectName();
			}
			return probe;
		}

		private static Probe Busy(Probe r)
		{
			return null;
		}

		private void Apply(Probe r)
		{
			bool num = r.State != State || r.Port != Port || r.Version != ArchicadVersion || r.Tapir != TapirVersion || r.Name != projectName || r.Dir != projectDir || r.Count != OpenCount;
			State = r.State;
			Port = r.Port;
			ArchicadVersion = r.Version;
			TapirVersion = r.Tapir;
			OpenCount = r.Count;
			projectName = r.Name ?? "";
			projectDir = r.Dir ?? "";
			if (num && r.State != Link.None)
			{
				Refine.LogEvent(string.Format("Archicad {0} en el puerto {1} · Tapir {2}", r.Version, r.Port, r.Tapir ?? "no"));
			}
			if (num && this.StateChanged != null)
			{
				this.StateChanged();
			}
		}

		private static string TitleProjectName()
		{
			try
			{
				Tuple<IntPtr, string> tuple = ArchicadWindow();
				if (tuple == null)
				{
					return "";
				}
				string item = tuple.Item2;
				int num = item.IndexOf(" - ", StringComparison.Ordinal);
				string text = ((num > 0) ? item.Substring(0, num).Trim() : "");
				if (text.Length == 0 || text.StartsWith("Archicad", StringComparison.OrdinalIgnoreCase))
				{
					return "";
				}
				if (text.Equals("Sin título", StringComparison.OrdinalIgnoreCase) || text.Equals("Untitled", StringComparison.OrdinalIgnoreCase))
				{
					return "";
				}
				return StripExt(text);
			}
			catch (Exception)
			{
				return "";
			}
		}

		private static string StripExt(string name)
		{
			string[] array = new string[3] { ".pln", ".pla", ".tpl" };
			foreach (string text in array)
			{
				if (name.EndsWith(text, StringComparison.OrdinalIgnoreCase))
				{
					return name.Substring(0, name.Length - text.Length);
				}
			}
			return name;
		}

		private static Tuple<IntPtr, string> ArchicadWindow()
		{
			Process[] processes = Process.GetProcesses();
			foreach (Process process in processes)
			{
				try
				{
					if (process.ProcessName.IndexOf("archicad", StringComparison.OrdinalIgnoreCase) < 0 || process.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(process.MainWindowTitle))
					{
						continue;
					}
					return Tuple.Create(process.MainWindowHandle, process.MainWindowTitle);
				}
				catch (Exception)
				{
				}
				finally
				{
					process.Dispose();
				}
			}
			return null;
		}

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr h);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr h, int cmd);

		[DllImport("user32.dll")]
		private static extern bool IsIconic(IntPtr h);

		private static void BringArchicadToFront()
		{
			try
			{
				Tuple<IntPtr, string> tuple = ArchicadWindow();
				if (tuple != null)
				{
					if (IsIconic(tuple.Item1))
					{
						ShowWindow(tuple.Item1, 9);
					}
					SetForegroundWindow(tuple.Item1);
				}
			}
			catch (Exception)
			{
			}
		}

		public void Capture(CaptureOptions o, string path, Action<string, string> done)
		{
			if (State != Link.Ready || o.Flag("snip"))
			{
				Snip(path, done);
				return;
			}
			bool go3d = o.Flag("go3d");
			int port = Port;
			Task.Run(delegate
			{
				string err = null;
				try
				{
					SaveWindow(port, go3d, path);
				}
				catch (AcException ex)
				{
					if (ex.Connection)
					{
						List<int> list = AcApi.Scan();
						int num = (list.Contains(preferredPort) ? preferredPort : list.FirstOrDefault());
						if (num > 0)
						{
							try
							{
								SaveWindow(num, go3d, path);
								port = num;
							}
							catch (AcException e)
							{
								err = Explain(e, go3d);
							}
						}
						else
						{
							err = "Archicad no responde. ¿Está abierto? También puedes marcar «Recortar de la pantalla».";
						}
					}
					else
					{
						err = Explain(ex, go3d);
					}
				}
				catch (Exception ex2)
				{
					err = "No se pudo capturar: " + ex2.Message;
				}
				ui.Post(delegate
				{
					if (err != null)
					{
						Refine.LogEvent("Captura fallida: " + err);
						Refresh(force: true);
						done(null, err);
					}
					else
					{
						done(path, null);
					}
				}, null);
			});
		}

		private static string Explain(AcException e, bool go3d)
		{
			string text = e.Message ?? "";
			if (e.Connection)
			{
				return text;
			}
			if (text.IndexOf("master layout", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return "Estás en un plano maestro: activa la ventana 3D (o marca «Pasar a la ventana 3D»).";
			}
			if (text.IndexOf("cannot be saved as a picture", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Failed to save the current window", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				if (!go3d)
				{
					return "La ventana activa no se puede capturar: activa la ventana 3D o marca «Pasar a la ventana 3D».";
				}
				return "Archicad no pudo guardar la ventana 3D. Prueba «Recortar de la pantalla».";
			}
			if (go3d && text.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return "No se pudo abrir la ventana 3D de Archicad: " + text;
			}
			return "Archicad no pudo guardar la vista: " + text;
		}

		private static void SaveWindow(int port, bool go3d, string path)
		{
			if (go3d)
			{
				string text = "";
				try
				{
					text = Refine.Str(AcApi.Tapir(port, "GetCurrentWindowType", null, 5000), "currentWindowType");
				}
				catch (AcException ex)
				{
					if (ex.Connection)
					{
						throw;
					}
				}
				if (text != "3DModel")
				{
					AcApi.Tapir(port, "ChangeWindow", new Dictionary<string, object> { { "windowType", "3DModel" } }, 30000);
					Thread.Sleep(600);
				}
			}
			string text2 = Path.Combine(Refine.TmpDir, "archicad_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".png");
			try
			{
				string text3 = Refine.Str(AcApi.Tapir(port, "SaveCurrentWindowAsImage", new Dictionary<string, object>
				{
					{ "imageFilePath", text2 },
					{ "format", "png" }
				}, 60000), "imageFilePath");
				if (text3.Length == 0)
				{
					text3 = text2;
				}
				if (!File.Exists(text3))
				{
					throw new AcException("Archicad no escribió la imagen.");
				}
				using (Image image = Util.LoadImage(text3))
				{
					if (image == null || image.Width < 16 || image.Height < 16)
					{
						throw new AcException("La imagen de Archicad está vacía.");
					}
					using (Bitmap bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format24bppRgb))
					{
						using (Graphics graphics = Graphics.FromImage(bitmap))
						{
							graphics.Clear(Color.White);
							graphics.DrawImage(image, 0, 0, image.Width, image.Height);
						}
						bitmap.Save(path, ImageFormat.Png);
					}
				}
				try
				{
					if (text3 != path)
					{
						File.Delete(text3);
					}
				}
				catch (Exception)
				{
				}
			}
			finally
			{
				try
				{
					if (File.Exists(text2))
					{
						File.Delete(text2);
					}
				}
				catch (Exception)
				{
				}
			}
		}

		private void Snip(string path, Action<string, string> done)
		{
			Form w = Window;
			bool wasVisible = w != null && w.Visible;
			if (wasVisible)
			{
				w.Hide();
			}
			if (FakeScreen == null)
			{
				BringArchicadToFront();
			}
			System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
			{
				Interval = ((FakeScreen != null) ? 50 : 450)
			};
			t.Tick += delegate
			{
				t.Stop();
				t.Dispose();
				string arg = null;
				string arg2 = null;
				try
				{
					Bitmap bitmap;
					Rectangle bounds;
					if (FakeScreen != null)
					{
						bitmap = FakeScreen();
						bounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
					}
					else
					{
						bitmap = SnipForm.GrabScreen(out bounds);
					}
					using (bitmap)
					{
						using (SnipForm snipForm = new SnipForm(bitmap, bounds))
						{
							DialogResult dialogResult;
							if (OnSnip != null)
							{
								snipForm.Show();
								OnSnip(snipForm);
								dialogResult = snipForm.DialogResult;
								if (snipForm.Visible)
								{
									snipForm.Close();
								}
							}
							else
							{
								dialogResult = snipForm.ShowDialog();
							}
							if (dialogResult == DialogResult.OK)
							{
								using (Bitmap bitmap2 = snipForm.Crop())
								{
									bitmap2.Save(path, ImageFormat.Png);
								}
								arg2 = path;
							}
							else
							{
								arg = "Recorte cancelado.";
							}
						}
					}
				}
				catch (Exception ex)
				{
					arg = "No se pudo recortar la pantalla: " + ex.Message;
				}
				if (wasVisible)
				{
					w.Show();
					w.Activate();
				}
				done(arg2, arg);
			};
			t.Start();
		}
	}
}
