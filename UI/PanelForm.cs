using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class PanelForm : Form, IJobListener
	{
		private class WebSession
		{
			public string Src;

			public string Site;

			public string Tag;

			public string Prompt;

			public string Context;

			public string Dest;

			public string Scale;

			public string Flow;

			public bool SiteReal;

			public bool Uploaded;

			public int? Hour;

			public int Seed;

			public DownloadWatcher Watcher;

			public DateTime Started;

			public uint ClipSeq;

			public bool Ready;
		}

		private readonly IHostUi ui;

		private static readonly string[] CtxNames = new string[7] { "Ninguno", "Selva", "Andino", "Desierto", "Playa", "Hielo", "Urbano" };

		private static readonly int[] ChipHours = new int[7] { 6, 9, 12, 15, 18, 19, 22 };

		private readonly IHost host;

		private Dictionary<string, object> cfg;

		private RenderJob job;

		private string resultPath;

		private string beforePath;

		private string capturePath;

		private DateTime? captureTime;

		private int? lastSeed;

		private double? coins;

		private double? coinsBefore;

		private bool accountBusy;

		private DateTime lastAccount = DateTime.MinValue;

		private Timer accountTimer;

		private int tasksRunning;

		private string jobTag;

		private string jobPrompt;

		private string jobContext;

		private int? jobHour;

		private Tuple<string, int, double?, string> pendingCost;

		private bool loading;

		private string errDetail = "";

		private HeaderBar header;

		private Panel side;

		private Panel pCreate;

		private HistoryPage pHistory;

		private AccountPage pAccount;

		private DarkScroll createScroll;

		private Card cBase;

		private Card cCtx;

		private Card cHour;

		private Card cPrompt;

		private Card cSeed;

		private SegBox camSeg;

		private CheckItem rbView;

		private CheckItem rbFile;

		private CheckItem chkSite;

		private readonly List<Tuple<CaptureOption, CheckItem>> optItems = new List<Tuple<CaptureOption, CheckItem>>();

		private HRow noteRow;

		private TextBlock lblNote;

		private FlatBtn btnNote;

		private InputBox txtFile;

		private InputBox txtExtra;

		private InputBox seedBox;

		private FlatBtn btnBrowse;

		private FlatBtn btnSite;

		private FlatBtn btnSitePaste;

		private FlatBtn btnGo;

		private FlatBtn btnKeep;

		private FlatBtn btnCapture;

		private FlatBtn btnPaste;

		private FlatBtn btnOpen;

		private FlatBtn btnFolder;

		private FlatBtn btnBig;

		private TextBox txtSite = new TextBox();

		private TextBlock lblSiteName;

		private TextBlock lblClock;

		private TextBlock lblMoment;

		private TextBlock lblFinal;

		private TextBlock lblSeedHint;

		private TextBlock lblGoHint;

		private TextBlock lblStatus;

		private TextBlock lblMeta;

		private ThumbBox siteThumb;

		private DashedBox siteBox;

		private Switch chkHour;

		private Switch chkCtx;

		private SunDial dial;

		private GridBox tiles;

		private WrapRow chips;

		private VStack fixedBox;

		private HRow randomBox;

		private ResBox res;

		private SegBox seedMode;

		private SegBox viewSeg;

		private BtnGroup ctx = new BtnGroup();

		private BtnGroup chipGroup = new BtnGroup();

		private StateIcon stateIcon;

		private CompareView compare;

		private ToolTip tips = new ToolTip();

		private Timer tick = new Timer
		{
			Interval = 1000
		};

		private Tuple<string, double, DateTime> phase;

		private Timer saveTimer;

		private string lastThumb;

		private string lastSiteThumb;

		private string outputNote = "";

		private int lastRun;

		private string lastError;

		private WebSession web;

		private Card webGuide;

		private FlatBtn btnWeb;

		private readonly Timer webTimer = new Timer
		{
			Interval = 1200
		};

		public const string WebButtonText = "Generar en la web · créditos gratis";

		public static Func<uint> ClipSeqOverride;

		public static Func<Image> ClipImageOverride;

		private static bool clipBroken;

		private string UiKey => ui.UiKey;

		public string ViewMode
		{
			get
			{
				return camSeg.Group.Value ?? "pie";
			}
			set
			{
				camSeg.Group.Value = value;
			}
		}

		public bool ContextOn
		{
			get
			{
				return chkCtx.Checked;
			}
			set
			{
				chkCtx.Checked = value;
			}
		}

		private int SeedValue
		{
			get
			{
				if (!int.TryParse(seedBox.Text, out var result))
				{
					return 1;
				}
				return Math.Max(1, Math.Min(999999, result));
			}
			set
			{
				seedBox.Text = Math.Max(1, Math.Min(999999, value)).ToString();
			}
		}

		public bool SitePhotoOn
		{
			get
			{
				if (chkCtx.Checked && chkSite.Checked)
				{
					return File.Exists(txtSite.Text.Trim());
				}
				return false;
			}
		}

		public int? CurrentHour
		{
			get
			{
				if (!chkHour.Checked)
				{
					return null;
				}
				return dial.Hour;
			}
		}

		public Dictionary<string, object> Config => cfg;

		public CompareView Compare => compare;

		public bool Busy => job != null;

		public string StatusText => lblStatus.Text;

		public string FinalPromptText => lblFinal.Text;

		public string AccountText => header.CoinsLine;

		public bool ReloadSpinning => header.Reload.Spinning;

		public string PhaseText
		{
			get
			{
				if (!compare.BusyVisible)
				{
					return "";
				}
				return compare.BusyTitle + "\n" + compare.BusyText;
			}
		}

		public string ErrorText => compare.ErrorText ?? "";

		public string ErrorDetail => errDetail;

		public string MetaLine => lblMeta.Text;

		public string GoText => btnGo.Text;

		public string ResultPath => resultPath;

		public AccountPage Account => pAccount;

		public HistoryPage History => pHistory;

		public bool ContextsEnabled => ctx.Items.All((FlatBtn c) => c.Enabled);

		public int DialHour => dial.Hour;

		public SunDial Dial => dial;

		public string NoteText
		{
			get
			{
				if (!Flex.IsShown(noteRow))
				{
					return "";
				}
				return lblNote.Text;
			}
		}

		public string NoteLinkText
		{
			get
			{
				if (!Flex.IsShown(noteRow) || !Flex.IsShown(btnNote))
				{
					return "";
				}
				return btnNote.Text;
			}
		}

		public string SceneText => header.Scene;

		public bool WebActive => web != null;

		public bool WebReady
		{
			get
			{
				if (web != null)
				{
					return web.Ready;
				}
				return false;
			}
		}

		public bool WebUploaded
		{
			get
			{
				if (web != null)
				{
					return web.Uploaded;
				}
				return false;
			}
		}

		public string WebFlowPath
		{
			get
			{
				if (web == null)
				{
					return null;
				}
				return web.Flow;
			}
		}

		public bool WebGuideShown
		{
			get
			{
				if (webGuide != null)
				{
					return webGuide.Visible;
				}
				return false;
			}
		}

		public string WebButtonLabel => btnWeb.Text;

		public string WebPrompt
		{
			get
			{
				if (web == null)
				{
					return null;
				}
				return web.Prompt;
			}
		}

		public PanelForm(IHost host)
		{
			this.host = host;
			ui = (host as IHostUi) ?? new RevitUi();
			Refine.Host = host.HostName;
			cfg = Refine.LoadConfig();
			capturePath = Path.Combine(Refine.TmpDir, ui.CaptureFile);
			if (File.Exists(capturePath))
			{
				captureTime = File.GetLastWriteTime(capturePath);
			}
			else
			{
				capturePath = null;
			}
			Text = string.Format("{0}  v{1} {2}", "Refine AI.ken", Refine.Version, "BETA");
			base.AutoScaleMode = AutoScaleMode.None;
			Theme.Init(this);
			Font = Theme.Body();
			BackColor = Theme.Bg;
			ForeColor = Theme.Text;
			base.StartPosition = FormStartPosition.Manual;
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			int num = Math.Min(Theme.Px(1220f), workingArea.Width - 40);
			int num2 = Math.Min(Theme.Px(800f), workingArea.Height - 40);
			base.Bounds = new Rectangle(workingArea.Left + (workingArea.Width - num) / 2, workingArea.Top + (workingArea.Height - num2) / 2, num, num2);
			MinimumSize = new Size(Math.Min(Theme.Px(920f), workingArea.Width), Math.Min(Theme.Px(640f), workingArea.Height));
			base.ShowInTaskbar = ui.Standalone;
			base.KeyPreview = true;
			try
			{
				string text = Path.Combine(Path.GetDirectoryName(typeof(PanelForm).Assembly.Location) ?? "", "icons", "refine_ai_ken.ico");
				if (File.Exists(text))
				{
					base.Icon = new Icon(text);
				}
			}
			catch (Exception)
			{
			}
			tick.Tick += delegate
			{
				TickPhase();
			};
			loading = true;
			Build();
			RestoreUi();
			loading = false;
			RefreshAll();
			LoadLastResult();
			RefreshAccount();
		}

		private void Build()
		{
			SuspendLayout();
			base.Controls.Add(BuildViewer());
			side = new Panel
			{
				Dock = DockStyle.Left,
				Width = Theme.Px(376f),
				BackColor = Theme.Bg
			};
			side.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Theme.Line))
				{
					e.Graphics.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height);
				}
			};
			base.Controls.Add(side);
			header = new HeaderBar
			{
				Dock = DockStyle.Top
			};
			header.Coins.Click += delegate
			{
				if (Refine.Str(cfg, "api_key").Length == 0)
				{
					ShowTab("cuenta");
				}
				else
				{
					RefreshAccount(manual: true);
				}
			};
			header.Reload.Click += delegate
			{
				if (Refine.Str(cfg, "api_key").Length == 0)
				{
					ShowTab("cuenta");
				}
				else
				{
					RefreshAccount(manual: true);
				}
			};
			tips.SetToolTip(header.Coins, "Créditos de RunningHub · clic para actualizar");
			tips.SetToolTip(header.Reload, "Actualizar créditos");
			BtnGroup btnGroup = new BtnGroup();
			string[][] array = new string[3][]
			{
				new string[2] { "crear", "Crear" },
				new string[2] { "historial", "Historial" },
				new string[2] { "cuenta", "Cuenta" }
			};
			foreach (string[] array2 in array)
			{
				FlatBtn b = new FlatBtn(BtnKind.Tab, array2[1]);
				btnGroup.Add(b, array2[0]);
				header.AddTab(b);
			}
			btnGroup.Value = "crear";
			btnGroup.Changed += delegate(string v)
			{
				ShowTab(v);
			};
			base.Controls.Add(header);
			header.Scene = host.ProjectName;
			pCreate = BuildCreate();
			pHistory = new HistoryPage(this)
			{
				Dock = DockStyle.Fill,
				Visible = false
			};
			pAccount = new AccountPage(this)
			{
				Dock = DockStyle.Fill,
				Visible = false
			};
			pAccount.Saved += delegate
			{
				cfg = Refine.LoadConfig();
				RefreshAccount();
				RefreshAll();
			};
			side.Controls.Add(pCreate);
			side.Controls.Add(pHistory);
			side.Controls.Add(pAccount);
			ResumeLayout(performLayout: true);
			base.KeyDown += OnKey;
			base.Activated += delegate
			{
				if (pAccount.Visible)
				{
					pAccount.TakeClipboard(force: false);
				}
				header.Scene = host.ProjectName;
				header.Invalidate();
				ui.Refresh();
				if ((DateTime.Now - lastAccount).TotalSeconds > 30.0)
				{
					RefreshAccount();
				}
			};
			accountTimer = new Timer
			{
				Interval = 120000
			};
			accountTimer.Tick += delegate
			{
				if (base.Visible && base.WindowState != FormWindowState.Minimized)
				{
					RefreshAccount();
				}
			};
			accountTimer.Start();
			base.FormClosed += delegate
			{
				accountTimer.Stop();
			};
			ui.StateChanged += delegate
			{
				if (!base.IsDisposed)
				{
					header.Scene = host.ProjectName;
					header.Invalidate();
					RefreshAll();
				}
			};
		}

		private void UpdateNote()
		{
			string note = ui.Note;
			bool flag = !string.IsNullOrEmpty(note);
			if (Flex.IsShown(noteRow) != flag)
			{
				Flex.SetShown(noteRow, flag);
			}
			if (flag)
			{
				if (lblNote.Text != note)
				{
					lblNote.Text = note;
				}
				if (lblNote.Dot != ui.NoteDot)
				{
					lblNote.Dot = ui.NoteDot;
					lblNote.Invalidate();
				}
				string noteLink = ui.NoteLink;
				bool flag2 = !string.IsNullOrEmpty(noteLink);
				if (flag2 && btnNote.Text != noteLink)
				{
					btnNote.Text = noteLink;
					btnNote.AutoFit();
				}
				if (Flex.IsShown(btnNote) != flag2)
				{
					Flex.SetShown(btnNote, flag2);
				}
				noteRow.PerformLayout();
			}
		}

		private Panel BuildCreate()
		{
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Theme.Bg
			};
			VStack vStack = new VStack
			{
				Gap = 10,
				Pad = new Padding(14, 14, 6, 14),
				BackColor = Theme.Bg
			};
			cBase = new Card("01", "Imagen base", collapsible: true, chevron: true, opened: false);
			rbView = new CheckItem(ui.ViewLabel, radio: true)
			{
				Group = "src",
				Checked = true
			};
			rbFile = new CheckItem("Imagen propia (archivo o Ctrl+V)", radio: true)
			{
				Group = "src"
			};
			rbView.CheckedChanged += delegate
			{
				Changed();
			};
			rbFile.CheckedChanged += delegate
			{
				Changed();
			};
			GridBox gridBox = new GridBox
			{
				Columns = 2,
				Gap = 10,
				RowHeight = 22,
				RowGap = 7,
				BackColor = Theme.Surf,
				Padding = new Padding(0)
			};
			CaptureOption[] options = ui.Options;
			foreach (CaptureOption captureOption in options)
			{
				CheckItem checkItem = new CheckItem(captureOption.Label)
				{
					Checked = captureOption.Default,
					Ink = Theme.Soft,
					Font = Theme.Body(12f)
				};
				tips.SetToolTip(checkItem, captureOption.Tip);
				checkItem.CheckedChanged += delegate
				{
					Changed();
				};
				optItems.Add(Tuple.Create(captureOption, checkItem));
				gridBox.Controls.Add(checkItem);
			}
			int colW = Theme.Px(138f);
			if (optItems.Count == 1 || optItems.Any((Tuple<CaptureOption, CheckItem> t) => TextRenderer.MeasureText(t.Item1.Label, Theme.Body(12f)).Width + Theme.Px(32f) > colW))
			{
				gridBox.Columns = 1;
			}
			VStack vStack2 = new VStack
			{
				Gap = 8,
				Pad = new Padding(24, 0, 0, 0),
				BackColor = Theme.Surf
			};
			if (optItems.Count > 0)
			{
				vStack2.Controls.Add(gridBox);
			}
			lblNote = new TextBlock("", 12f, Theme.Muted)
			{
				Dot = Theme.Muted
			};
			btnNote = new FlatBtn(BtnKind.Link, "Más");
			btnNote.Click += delegate
			{
				ui.NoteLinkClicked();
			};
			noteRow = new HRow(lblNote, btnNote)
			{
				Grow = lblNote,
				Gap = 8,
				BackColor = Theme.Surf
			};
			vStack2.Controls.Add(noteRow);
			Flex.SetShown(noteRow, on: false);
			txtFile = new InputBox("Elige un PNG o JPG…");
			txtFile.Box.TextChanged += delegate
			{
				Changed();
			};
			btnBrowse = new FlatBtn(BtnKind.Square, "", "folder")
			{
				IconSize = 16f
			};
			btnBrowse.Click += delegate
			{
				Safe(delegate
				{
					Browse(site: false);
				});
			};
			tips.SetToolTip(btnBrowse, "Elegir imagen");
			HRow value = new HRow(txtFile, btnBrowse)
			{
				Grow = txtFile,
				Gap = 6,
				BackColor = Theme.Surf
			};
			VStack vStack3 = new VStack
			{
				Pad = new Padding(24, 0, 0, 0),
				BackColor = Theme.Surf
			};
			vStack3.Controls.Add(value);
			cBase.Body.Controls.AddRange(new Control[4] { rbView, vStack2, rbFile, vStack3 });
			vStack.Controls.Add(cBase);
			chkCtx = new Switch
			{
				BackColor = Theme.Surf,
				Checked = true
			};
			tips.SetToolTip(chkCtx, "Apagado: no se agrega entorno ni vista de cámara. Con «Luz y hora» también apagada, queda solo el prompt base");
			chkCtx.CheckedChanged += delegate
			{
				Changed();
			};
			cCtx = new Card("02", "Entorno", collapsible: true, chevron: true, opened: true, chkCtx);
			camSeg = new SegBox(BtnKind.Pill, Theme.Bg, Theme.Border2, 2, new string[3] { "pie", "A pie", "cam_pie" }, new string[3] { "elevada", "Elevada", "cam_elevada" }, new string[3] { "dron", "Dron", "cam_dron" })
			{
				BackColor = Theme.Surf
			};
			camSeg.Group.Value = "pie";
			camSeg.Group.Changed += delegate
			{
				Changed();
			};
			tips.SetToolTip(camSeg.Group.Items[0], "A pie · cámara a la altura de una persona");
			tips.SetToolTip(camSeg.Group.Items[1], "Elevada · cámara alta (piso alto, poste): se ve el horizonte");
			tips.SetToolTip(camSeg.Group.Items[2], "Dron · vista aérea: el entorno se ve desde arriba");
			TextBlock textBlock = new TextBlock("Vista de la cámara", 12f, Theme.Soft)
			{
				BackColor = Theme.Surf,
				SingleLine = true
			};
			HRow hRow = new HRow(textBlock, camSeg)
			{
				Grow = textBlock,
				Gap = 8,
				BackColor = Theme.Surf
			};
			tiles = new GridBox
			{
				Columns = 4,
				Gap = 6,
				RowHeight = 62,
				BackColor = Theme.Surf
			};
			for (int num2 = 0; num2 < Refine.Contexts.Length; num2++)
			{
				string[] array = Refine.Contexts[num2];
				FlatBtn flatBtn = new FlatBtn(BtnKind.Tile, (num2 < CtxNames.Length) ? CtxNames[num2] : array[1], array[0]);
				tips.SetToolTip(flatBtn, array[2]);
				ctx.Add(flatBtn, array[0]);
				tiles.Controls.Add(flatBtn);
			}
			ctx.Value = "ninguno";
			ctx.Changed += delegate
			{
				Changed();
			};
			chkSite = new CheckItem("Usar una foto real del lugar");
			tips.SetToolTip(chkSite, "Pon el edificio en el terreno de una foto del sitio: mismo suelo, vegetación y entorno");
			chkSite.CheckedChanged += delegate
			{
				Changed();
			};
			txtSite.TextChanged += delegate
			{
				Changed();
			};
			siteThumb = new ThumbBox(44, 30);
			lblSiteName = new TextBlock("Elige o pega una foto", 12f, Theme.Soft)
			{
				SingleLine = true
			};
			btnSite = new FlatBtn(BtnKind.Ghost, "Elegir");
			btnSite.Click += delegate
			{
				Safe(delegate
				{
					Browse(site: true);
				});
			};
			btnSitePaste = new FlatBtn(BtnKind.Square, "", "paste")
			{
				IconSize = 16f
			};
			btnSitePaste.Click += delegate
			{
				Safe(delegate
				{
					Paste(site: true);
				});
			};
			tips.SetToolTip(btnSitePaste, "Pegar foto del lugar copiada");
			siteBox = new DashedBox(siteThumb, lblSiteName, btnSite, btnSitePaste)
			{
				Grow = lblSiteName,
				Gap = 8
			};
			cCtx.Body.Controls.AddRange(new Control[4] { hRow, tiles, chkSite, siteBox });
			vStack.Controls.Add(cCtx);
			chkHour = new Switch
			{
				BackColor = Theme.Surf
			};
			tips.SetToolTip(chkHour, "Apagado: se mantiene la luz y el cielo de la imagen base");
			chkHour.CheckedChanged += delegate
			{
				Changed();
			};
			cHour = new Card("03", "Luz y hora", collapsible: true, chevron: false, opened: true, chkHour);
			lblClock = new TextBlock("10:00", 30f, Theme.Text, head: true)
			{
				Width = Theme.Px(96f)
			};
			lblMoment = new TextBlock("", 13f, Theme.Muted)
			{
				SingleLine = true,
				Width = Theme.Px(120f)
			};
			HRow hRow2 = new HRow(lblClock, lblMoment)
			{
				Gap = 10,
				BackColor = Theme.Surf,
				Grow = lblMoment
			};
			dial = new SunDial
			{
				BackColor = Theme.Surf
			};
			tips.SetToolTip(dial, "Arrastra el sol para elegir la hora (también con la rueda del ratón)");
			dial.HourChanged += delegate(int h)
			{
				OnHour(h);
			};
			chips = new WrapRow
			{
				BackColor = Theme.Surf
			};
			for (int num3 = 0; num3 < Refine.Moments.Length; num3++)
			{
				FlatBtn flatBtn2 = new FlatBtn(BtnKind.Chip, Refine.Moments[num3].Name);
				int hh = ChipHours[num3];
				chipGroup.Add(flatBtn2, num3.ToString());
				flatBtn2.Click += delegate
				{
					dial.Hour = hh;
				};
				chips.Controls.Add(flatBtn2);
			}
			cHour.Body.Controls.AddRange(new Control[3] { hRow2, dial, chips });
			vStack.Controls.Add(cHour);
			cPrompt = new Card("04", "Indicaciones");
			txtExtra = new InputBox("En inglés: add trees, add people…");
			txtExtra.Box.TextChanged += delegate
			{
				Changed();
			};
			lblFinal = new TextBlock("", 11.5f, Theme.Final);
			tips.SetToolTip(lblFinal, "Prompt que se enviará. El prompt base se cambia en Cuenta > Ajustes avanzados");
			cPrompt.Body.Controls.AddRange(new Control[2] { txtExtra, lblFinal });
			vStack.Controls.Add(cPrompt);
			seedMode = new SegBox(BtnKind.Pill, Theme.Bg, Theme.Border2, 2, new string[2] { "random", "Aleatoria" }, new string[2] { "fixed", "Fija" })
			{
				BackColor = Theme.Surf
			};
			seedMode.Group.Value = "random";
			seedMode.Group.Changed += delegate
			{
				Changed();
			};
			cSeed = new Card("05", "Variación", collapsible: false, chevron: true, opened: true, seedMode);
			seedBox = new InputBox("", password: false, Theme.Body(15f, semi: true))
			{
				AccentBorder = true
			};
			seedBox.Box.MaxLength = 6;
			seedBox.Box.KeyPress += delegate(object s, KeyPressEventArgs e)
			{
				if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
				{
					e.Handled = true;
				}
			};
			seedBox.Box.TextChanged += delegate
			{
				string text = new string(seedBox.Box.Text.Where(char.IsDigit).ToArray());
				if (text != seedBox.Box.Text)
				{
					seedBox.Box.Text = text;
				}
				Changed();
			};
			seedBox.Text = "1";
			TextBlock textBlock2 = new TextBlock("Número", 13f, Theme.Soft)
			{
				SingleLine = true,
				Width = Theme.Px(58f)
			};
			HRow value2 = new HRow(textBlock2, seedBox)
			{
				Grow = seedBox,
				BackColor = Theme.Surf
			};
			fixedBox = new VStack
			{
				Gap = 8,
				BackColor = Theme.Surf
			};
			fixedBox.Controls.Add(value2);
			fixedBox.Controls.Add(new TextBlock("Con el mismo número y la misma imagen sale el mismo resultado: sirve para probar cambios de prompt."));
			lblSeedHint = new TextBlock("Cada render usa una al azar.");
			btnKeep = new FlatBtn(BtnKind.GhostRound, "Fijar la última");
			btnKeep.Click += delegate
			{
				KeepSeed(lastSeed);
			};
			tips.SetToolTip(btnKeep, "Repite el último resultado en el próximo render (útil para probar cambios de prompt)");
			randomBox = new HRow(lblSeedHint, btnKeep)
			{
				Grow = lblSeedHint,
				BackColor = Theme.Surf
			};
			cSeed.Body.Controls.AddRange(new Control[2] { fixedBox, randomBox });
			vStack.Controls.Add(cSeed);
			Card[] array2 = new Card[4] { cBase, cCtx, cHour, cPrompt };
			for (int num = 0; num < array2.Length; num++)
			{
				array2[num].Toggled += delegate
				{
					SaveUiSoon();
				};
			}
			createScroll = new DarkScroll(vStack)
			{
				Dock = DockStyle.Fill,
				BackColor = Theme.Bg
			};
			VStack foot = new VStack
			{
				Gap = 10,
				Pad = new Padding(14, 14, 14, 12),
				BackColor = Theme.Bg,
				Dock = DockStyle.Bottom
			};
			foot.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Theme.Line))
				{
					e.Graphics.DrawLine(pen, 0, 0, foot.Width, 0);
				}
			};
			res = new ResBox
			{
				BackColor = Theme.Bg
			};
			res.Group.Value = "2K";
			res.Group.Changed += delegate
			{
				RenderAccount();
				Changed();
			};
			tips.SetToolTip(res.Group.Items[0], "Rápido y económico");
			tips.SetToolTip(res.Group.Items[1], "Equilibrio calidad / costo");
			tips.SetToolTip(res.Group.Items[2], "Máximo detalle: tarda más y cuesta más créditos");
			btnGo = new FlatBtn(BtnKind.Primary, "Generar render");
			btnGo.Click += delegate
			{
				if (job != null)
				{
					SetStatus("Cancelando…");
					job.Cancel();
				}
				else
				{
					Safe(Generate);
				}
			};
			lblGoHint = new TextBlock("")
			{
				Center = true,
				SingleLine = true
			};
			foot.Controls.AddRange(new Control[4]
			{
				res,
				btnGo,
				BuildWebButton(),
				lblGoHint
			});
			foot.Height = foot.MeasureHeight(Theme.Px(376f));
			panel.Controls.Add(createScroll);
			panel.Controls.Add(foot);
			return panel;
		}

		private Control BuildViewer()
		{
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Theme.Viewer,
				Padding = new Padding(Theme.Px(22f), Theme.Px(18f), Theme.Px(22f), Theme.Px(10f))
			};
			Panel top = new Panel
			{
				Dock = DockStyle.Top,
				Height = Theme.Px(50f),
				BackColor = Theme.Viewer
			};
			viewSeg = new SegBox(BtnKind.VPill, Theme.Surf, Theme.Border, 3, new string[2] { "compare", "Comparar" }, new string[2] { "before", "Antes" }, new string[2] { "after", "Después" })
			{
				BackColor = Theme.Viewer,
				Location = new Point(0, 0)
			};
			viewSeg.Group.Value = "compare";
			viewSeg.Group.Changed += delegate(string m)
			{
				compare.Mode = m;
				compare.Invalidate();
			};
			top.Controls.Add(viewSeg);
			btnCapture = Round("camera", ui.CaptureTip, delegate
			{
				Safe(delegate
				{
					DoCapture(null);
				});
			});
			btnPaste = Round("paste", "Pegar imagen copiada (Ctrl+V)", delegate
			{
				Safe(delegate
				{
					Paste(site: false);
				});
			});
			btnOpen = Round("image", "Abrir el render", delegate
			{
				if (resultPath != null)
				{
					Util.Open(resultPath);
				}
			});
			btnFolder = Round("folder", "Abrir la carpeta del render", delegate
			{
				if (resultPath != null)
				{
					Util.Open(Path.GetDirectoryName(resultPath));
				}
			});
			btnBig = Round("expand", "Comparar en pantalla completa", delegate
			{
				OpenBig();
			});
			FlatBtn[] rounds = new FlatBtn[5] { btnCapture, btnPaste, btnOpen, btnFolder, btnBig };
			FlatBtn[] array = rounds;
			foreach (FlatBtn flatBtn in array)
			{
				flatBtn.BackColor = Theme.Viewer;
				top.Controls.Add(flatBtn);
			}
			top.Layout += delegate
			{
				int num2 = top.Width;
				for (int num3 = rounds.Length - 1; num3 >= 0; num3--)
				{
					num2 -= rounds[num3].Width;
					rounds[num3].Location = new Point(num2, 0);
					num2 -= Theme.Px(8f);
				}
			};
			compare = new CompareView
			{
				Dock = DockStyle.Fill
			};
			compare.DoubleClick += delegate
			{
				OpenBig();
			};
			compare.ErrorClosed += delegate
			{
				if (btnGo.Text == "Reintentar")
				{
					btnGo.Text = "Generar render";
				}
			};
			compare.CopyDetail += delegate
			{
				try
				{
					Clipboard.SetText((errDetail.Length > 0) ? errDetail : (compare.ErrorText ?? ""));
					SetStatus("Detalle del error copiado.");
				}
				catch (Exception)
				{
				}
			};
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip
			{
				BackColor = Theme.Surf2,
				ForeColor = Theme.Text,
				ShowImageMargin = false
			};
			contextMenuStrip.Items.Add("Abrir el render", null, delegate
			{
				if (resultPath != null)
				{
					Util.Open(resultPath);
				}
			});
			contextMenuStrip.Items.Add("Abrir la carpeta", null, delegate
			{
				if (resultPath != null)
				{
					Util.Open(Path.GetDirectoryName(resultPath));
				}
			});
			contextMenuStrip.Items.Add("Copiar el render", null, delegate
			{
				if (compare.After != null)
				{
					try
					{
						Clipboard.SetImage(compare.After);
						SetStatus("Render copiado al portapapeles.");
					}
					catch (Exception)
					{
					}
				}
			});
			contextMenuStrip.Items.Add("Comparar en pantalla completa", null, delegate
			{
				OpenBig();
			});
			compare.ContextMenuStrip = contextMenuStrip;
			Panel status = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = Theme.Px(34f),
				BackColor = Theme.Viewer
			};
			stateIcon = new StateIcon
			{
				BackColor = Theme.Viewer,
				Visible = false
			};
			lblStatus = new TextBlock("Listo.")
			{
				SingleLine = true
			};
			lblMeta = new TextBlock("")
			{
				SingleLine = true
			};
			status.Controls.AddRange(new Control[3] { stateIcon, lblStatus, lblMeta });
			status.Layout += delegate
			{
				int num2 = (status.Height - stateIcon.Height) / 2 + Theme.Px(3f);
				stateIcon.Location = new Point(0, num2);
				int num3 = Math.Min(status.Width / 2, TextRenderer.MeasureText(lblMeta.Text, lblMeta.TFont).Width + Theme.Px(14f));
				int num4 = lblStatus.MeasureHeight(100);
				lblMeta.SetBounds(status.Width - num3, num2 + (stateIcon.Height - num4) / 2, num3, num4);
				int num5 = ((stateIcon.State.Length > 0) ? (stateIcon.Right + Theme.Px(8f)) : 0);
				lblStatus.SetBounds(num5, num2 + (stateIcon.Height - num4) / 2, Math.Max(10, status.Width - num3 - num5 - Theme.Px(18f)), num4);
				status.Invalidate(invalidateChildren: true);
			};
			lblMeta.TextChanged += delegate
			{
				status.PerformLayout();
			};
			panel.Controls.Add(compare);
			panel.Controls.Add(status);
			panel.Controls.Add(top);
			BuildWebGuide(panel);
			return panel;
		}

		private FlatBtn Round(string icon, string tip, EventHandler click)
		{
			FlatBtn flatBtn = new FlatBtn(BtnKind.Round, "", icon);
			tips.SetToolTip(flatBtn, tip);
			flatBtn.Click += click;
			return flatBtn;
		}

		private Dictionary<string, object> UiState()
		{
			return new Dictionary<string, object>
			{
				{
					"source",
					rbFile.Checked ? "file" : "view"
				},
				{
					"file",
					txtFile.Text.Trim()
				},
				{
					"opts",
					((IEnumerable<Tuple<CaptureOption, CheckItem>>)optItems).ToDictionary((Func<Tuple<CaptureOption, CheckItem>, string>)((Tuple<CaptureOption, CheckItem> t) => t.Item1.Key), (Func<Tuple<CaptureOption, CheckItem>, object>)((Tuple<CaptureOption, CheckItem> t) => t.Item2.Checked))
				},
				{
					"res",
					res.Group.Value ?? "2K"
				},
				{
					"context",
					ctx.Value ?? "ninguno"
				},
				{ "ctx_on", chkCtx.Checked },
				{
					"view",
					camSeg.Group.Value ?? "pie"
				},
				{ "site_on", chkSite.Checked },
				{
					"site_file",
					txtSite.Text.Trim()
				},
				{ "hour_on", chkHour.Checked },
				{
					"hour",
					(long)dial.Hour
				},
				{ "extra", txtExtra.Text },
				{
					"seed_mode",
					seedMode.Group.Value ?? "random"
				},
				{
					"seed",
					(long)SeedValue
				},
				{
					"open",
					new Dictionary<string, object>
					{
						{ "base", cBase.Open },
						{ "ctx", cCtx.Open },
						{ "hour", cHour.Open },
						{ "prompt", cPrompt.Open }
					}
				}
			};
		}

		private void RestoreUi()
		{
			object value;
			Dictionary<string, object> u = (cfg.TryGetValue(UiKey, out value) ? (value as Dictionary<string, object>) : null);
			if (u == null)
			{
				if (!host.CanCapture)
				{
					rbFile.Checked = true;
				}
				return;
			}
			Func<string, string> s = (string k) => Refine.Str(u, k);
			Func<string, bool> func = (string k) => u.ContainsKey(k) && u[k] is bool && (bool)u[k];
			if (s("source") == "file" || !host.CanCapture)
			{
				rbFile.Checked = true;
			}
			txtFile.Text = s("file");
			Dictionary<string, object> dictionary = (u.ContainsKey("opts") ? (u["opts"] as Dictionary<string, object>) : null);
			if (dictionary != null)
			{
				foreach (Tuple<CaptureOption, CheckItem> optItem in optItems)
				{
					if (dictionary.ContainsKey(optItem.Item1.Key) && dictionary[optItem.Item1.Key] is bool)
					{
						optItem.Item2.Checked = (bool)dictionary[optItem.Item1.Key];
					}
				}
			}
			if (new string[3] { "1K", "2K", "4K" }.Contains(s("res")))
			{
				res.Group.Value = s("res");
			}
			if (Refine.Contexts.Any((string[] c) => c[0] == s("context")))
			{
				ctx.Value = s("context");
			}
			if (Refine.Views.Any((string[] v) => v[0] == s("view")))
			{
				camSeg.Group.Value = s("view");
			}
			if (u.ContainsKey("ctx_on") && u["ctx_on"] is bool)
			{
				chkCtx.Checked = (bool)u["ctx_on"];
			}
			txtSite.Text = s("site_file");
			chkSite.Checked = func("site_on") && File.Exists(txtSite.Text);
			int? num = Refine.ParseInt(u.ContainsKey("hour") ? u["hour"] : null);
			if (num.HasValue)
			{
				dial.Hour = num.Value;
			}
			chkHour.Checked = func("hour_on");
			txtExtra.Text = s("extra");
			if (s("seed_mode") == "fixed")
			{
				seedMode.Group.Value = "fixed";
			}
			int? num2 = Refine.ParseInt(u.ContainsKey("seed") ? u["seed"] : null);
			if (num2.HasValue && num2.Value >= 1 && num2.Value <= 999999)
			{
				SeedValue = num2.Value;
			}
			Dictionary<string, object> dictionary2 = (u.ContainsKey("open") ? (u["open"] as Dictionary<string, object>) : null);
			if (dictionary2 == null)
			{
				return;
			}
			Tuple<string, Card>[] array = new Tuple<string, Card>[4]
			{
				Tuple.Create("base", cBase),
				Tuple.Create("ctx", cCtx),
				Tuple.Create("hour", cHour),
				Tuple.Create("prompt", cPrompt)
			};
			foreach (Tuple<string, Card> tuple in array)
			{
				if (dictionary2.ContainsKey(tuple.Item1) && dictionary2[tuple.Item1] is bool)
				{
					tuple.Item2.Open = (bool)dictionary2[tuple.Item1];
				}
			}
		}

		private void SaveUi()
		{
			cfg[UiKey] = UiState();
			try
			{
				Refine.SaveConfig(cfg);
			}
			catch (Exception)
			{
			}
		}

		private void SaveUiSoon()
		{
			if (saveTimer == null)
			{
				saveTimer = new Timer
				{
					Interval = 600
				};
				saveTimer.Tick += delegate
				{
					saveTimer.Stop();
					SaveUi();
				};
			}
			saveTimer.Stop();
			saveTimer.Start();
		}

		private void Changed()
		{
			if (!loading)
			{
				RefreshAll();
			}
		}

		public string CurrentPrompt()
		{
			return Refine.ScenePrompt(Refine.Str(cfg, "base_prompt"), ctx.Value, SitePhotoOn, CurrentHour, txtExtra.Text, camSeg.Group.Value ?? "pie", chkCtx.Checked);
		}

		private void OnHour(int h)
		{
			int num = Refine.MomentForHour(h);
			lblClock.Text = $"{h:00}:00";
			lblMoment.Text = Refine.Moments[num].Name;
			chipGroup.Value = num.ToString();
			Changed();
		}

		private void RefreshAll()
		{
			bool flag = rbFile.Checked;
			bool flag2 = job != null;
			rbView.Enabled = host.CanCapture;
			foreach (Tuple<CaptureOption, CheckItem> optItem in optItems)
			{
				optItem.Item2.Enabled = !flag && host.CanCapture && ui.OptionEnabled(optItem.Item1.Key);
			}
			UpdateNote();
			btnCapture.Enabled = host.CanCapture && !flag2;
			InputBox inputBox = txtFile;
			bool enabled = (btnBrowse.Enabled = flag);
			inputBox.Enabled = enabled;
			ctx.Enabled = !SitePhotoOn;
			if (Flex.IsShown(siteBox) != chkSite.Checked)
			{
				Flex.SetShown(siteBox, chkSite.Checked);
			}
			string text = txtSite.Text.Trim();
			lblSiteName.Text = ((text.Length > 0) ? Path.GetFileName(text) : "Elige o pega una foto");
			tips.SetToolTip(lblSiteName, text);
			UpdateSiteThumb();
			dial.Active = chkHour.Checked;
			cHour.Allowed = chkHour.Checked;
			bool flag4 = seedMode.Group.Value == "fixed";
			if (Flex.IsShown(fixedBox) != flag4 || Flex.IsShown(randomBox) == flag4)
			{
				Flex.SetShown(fixedBox, flag4);
				Flex.SetShown(randomBox, !flag4);
				cSeed.PerformLayout();
			}
			TextBlock textBlock = lblSeedHint;
			object obj;
			if (!lastSeed.HasValue)
			{
				obj = "";
			}
			else
			{
				int? num = lastSeed;
				obj = " Última: " + num;
			}
			textBlock.Text = "Cada render usa una al azar." + (string)obj;
			btnKeep.Enabled = lastSeed.HasValue;
			lblFinal.Text = CurrentPrompt();
			string text2 = ((camSeg.Group.Value == "dron") ? " · Dron" : ((camSeg.Group.Value == "elevada") ? " · Elevada" : ""));
			cCtx.Allowed = chkCtx.Checked;
			cCtx.SetSummary((!chkCtx.Checked) ? "Sin entorno" : ((SitePhotoOn ? "Foto del lugar" : CtxName(ctx.Value)) + text2));
			UpdateThumb();
			UpdateGoHint();
			createScroll.PerformLayout();
			if (!loading)
			{
				SaveUiSoon();
			}
		}

		private static string CtxName(string key)
		{
			for (int i = 0; i < Refine.Contexts.Length; i++)
			{
				if (Refine.Contexts[i][0] == key)
				{
					if (i >= CtxNames.Length)
					{
						return key;
					}
					return CtxNames[i];
				}
			}
			object obj;
			if (!(key == "foto"))
			{
				obj = key;
				if (obj == null)
				{
					return "";
				}
			}
			else
			{
				obj = "Foto del lugar";
			}
			return (string)obj;
		}

		private void UpdateThumb()
		{
			string text = (rbFile.Checked ? txtFile.Text.Trim() : capturePath);
			string text2 = text + (rbFile.Checked ? "" : (captureTime.HasValue ? captureTime.Value.Ticks.ToString() : ""));
			string text3 = (rbFile.Checked ? "Imagen propia" : ui.ViewSummary);
			if (!(text2 == lastThumb) || !(cBase.Summary == text3))
			{
				lastThumb = text2;
				cBase.SetSummary(text3, (text != null && File.Exists(text)) ? Util.Cover(text, Theme.Px(40f), Theme.Px(26f), Theme.Pf(4f)) : null);
			}
		}

		private void UpdateSiteThumb()
		{
			string text = txtSite.Text.Trim();
			if (!(text == lastSiteThumb))
			{
				lastSiteThumb = text;
				siteThumb.SetPath(text);
			}
		}

		private void UpdateGoHint()
		{
			if (job != null)
			{
				lblGoHint.Text = "Puedes seguir trabajando en " + host.HostName;
				return;
			}
			string tag = res.Group.Value ?? "2K";
			double? num = Refine.AvgCost(cfg, tag);
			double? num2 = Refine.AvgTime(cfg, tag);
			List<string> list = new List<string>();
			if (num.HasValue)
			{
				list.Add("≈ " + Refine.FmtCredits(num.Value) + " créditos");
			}
			if (num2.HasValue)
			{
				list.Add("~" + Refine.FmtSecs(num2.Value));
			}
			lblGoHint.Text = ((list.Count > 0) ? string.Join(" · ", list.ToArray()) : "1K rápido · 2K equilibrio · 4K máximo detalle");
		}

		public void SetStatus(string t)
		{
			SetStatus(t, error: false);
		}

		public void SetStatus(string t, bool error)
		{
			lblStatus.Text = t ?? "";
			lblStatus.Ink = (error ? Theme.Hex("#FF8C8C") : Theme.Muted);
			lblStatus.Invalidate();
			tips.SetToolTip(lblStatus, t ?? "");
		}

		private void SetState(string s)
		{
			stateIcon.State = s;
			stateIcon.Visible = !string.IsNullOrEmpty(s);
			stateIcon.Parent.PerformLayout();
		}

		private void ShowBase(string path)
		{
			if (job == null)
			{
				compare.SetImages(Util.LoadImage(path), null);
				SyncView();
				SetState("");
				HideError();
			}
		}

		private void SyncView()
		{
			foreach (FlatBtn item in viewSeg.Group.Items)
			{
				item.Enabled = compare.Both;
			}
			btnBig.Enabled = !compare.Empty;
		}

		private void HideError()
		{
			compare.ShowError(null);
			if (btnGo.Text == "Reintentar")
			{
				btnGo.Text = "Generar render";
			}
		}

		private void DoCapture(Action<string> then)
		{
			if (!host.CanCapture)
			{
				SetStatus(ui.NoCaptureText);
				return;
			}
			SetStatus("Capturando la vista…");
			CaptureOptions captureOptions = new CaptureOptions
			{
				LongSide = Refine.IntOf(cfg, "capture_long_side", 2048)
			};
			foreach (Tuple<CaptureOption, CheckItem> optItem in optItems)
			{
				captureOptions.Flags[optItem.Item1.Key] = optItem.Item2.Checked && ui.OptionEnabled(optItem.Item1.Key);
			}
			captureOptions.NoShadows = captureOptions.Flag("no_shadows");
			captureOptions.HideAnnotations = captureOptions.Flag("annotations");
			captureOptions.Realistic = captureOptions.Flag("realistic");
			string path = Path.Combine(Refine.TmpDir, ui.CaptureFile);
			host.Capture(captureOptions, path, delegate(string p, string err)
			{
				Safe(delegate
				{
					if (err != null)
					{
						SetStatus(err, error: true);
					}
					else
					{
						capturePath = p;
						captureTime = DateTime.Now;
						if (!rbView.Checked && host.CanCapture)
						{
							rbView.Checked = true;
						}
						header.Scene = host.ProjectName;
						header.Invalidate();
						RefreshAll();
						if (then == null)
						{
							ShowBase(p);
						}
						Size? size = Util.ImageSize(p);
						SetStatus(string.Format("Captura lista{0} · {1:HH:mm}", size.HasValue ? $" · {size.Value.Width} × {size.Value.Height} px" : "", captureTime.Value));
						if (then != null)
						{
							then(p);
						}
					}
				});
			});
		}

		private void Browse(bool site)
		{
			using (OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = (site ? "Foto del lugar" : "Elegir imagen base"),
				Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
			})
			{
				if (openFileDialog.ShowDialog(this) == DialogResult.OK)
				{
					UsePicked(site, openFileDialog.FileName, pasted: false);
				}
			}
		}

		private void Paste(bool site)
		{
			string text = Util.FromClipboard(site ? "lugar" : "pegada");
			if (text == null)
			{
				SetStatus("No hay ninguna imagen copiada. Copia una imagen (o un archivo de imagen) y vuelve a pegar.");
			}
			else
			{
				UsePicked(site, text, pasted: true);
			}
		}

		public void UsePicked(bool site, string path, bool pasted)
		{
			if (site)
			{
				txtSite.Text = path;
				chkSite.Checked = true;
				SetStatus(pasted ? "Foto del lugar pegada." : "Foto del lugar elegida.");
			}
			else
			{
				rbFile.Checked = true;
				txtFile.Text = path;
				Size? size = Util.ImageSize(path);
				ShowBase(path);
				SetStatus((pasted && size.HasValue) ? $"Imagen pegada: {size.Value.Width} × {size.Value.Height} px. Se usará como imagen base." : "Imagen base elegida.");
			}
			RefreshAll();
		}

		private void OnKey(object sender, KeyEventArgs e)
		{
			if (!e.Control || e.KeyCode != Keys.V || base.ActiveControl is TextBoxBase || base.ActiveControl is InputBox)
			{
				return;
			}
			Safe(delegate
			{
				string text = Util.FromClipboard("pegada");
				if (text != null)
				{
					UsePicked(site: false, text, pasted: true);
					KeyEventArgs e2 = e;
					bool handled = (e.SuppressKeyPress = true);
					e2.Handled = handled;
				}
			});
		}

		public void ShowTab(string name)
		{
			pCreate.Visible = name == "crear";
			pHistory.Visible = name == "historial";
			pAccount.Visible = name == "cuenta";
			foreach (FlatBtn tab in header.Tabs)
			{
				if ((string)tab.Value == name && !tab.Checked)
				{
					tab.Checked = true;
				}
			}
			if (name == "historial")
			{
				pHistory.Reload();
			}
			if (name == "cuenta")
			{
				pAccount.Load(cfg);
			}
		}

		private void RenderAccount()
		{
			UpdateGoHint();
			if (Refine.Str(cfg, "api_key").Length == 0)
			{
				header.SetCoins(Theme.Red, "", "Conectar cuenta");
				return;
			}
			if (!coins.HasValue)
			{
				header.SetCoins(Theme.Green, "", "Cuenta conectada");
				return;
			}
			string text = res.Group.Value ?? "2K";
			string text2 = "créditos";
			double? num = Refine.AvgCost(cfg, text);
			Color dot = Theme.Green;
			if (num.HasValue)
			{
				int num2 = (int)(coins.Value / num.Value);
				dot = ((num2 < 1) ? Theme.Red : ((num2 < 3) ? Theme.Amber : Theme.Green));
				text2 += $" · ≈ {num2} en {text}";
			}
			if (tasksRunning > 0)
			{
				text2 = text2 + " · " + tasksRunning + " en curso";
			}
			header.SetCoins(dot, Refine.FmtCredits(coins.Value), text2);
		}

		public void RefreshAccount()
		{
			RefreshAccount(manual: false);
		}

		public async void RefreshAccount(bool manual)
		{
			RenderAccount();
			if (Refine.Str(cfg, "api_key").Length == 0 || accountBusy)
			{
				return;
			}
			accountBusy = true;
			header.Reload.Spinning = true;
			bool ok = false;
			try
			{
				Dictionary<string, object> dictionary = await new RunningHubClient(Refine.Str(cfg, "api_key"), Refine.Str(cfg, "base_url")).AccountStatus();
				if (base.IsDisposed)
				{
					return;
				}
				double? now = Refine.ParseCredits(dictionary);
				if (now.HasValue)
				{
					coins = now;
				}
				tasksRunning = Refine.ParseInt(dictionary.ContainsKey("currentTaskCounts") ? dictionary["currentTaskCounts"] : null).GetValueOrDefault();
				lastAccount = DateTime.Now;
				ok = true;
				tips.SetToolTip(header.Coins, "Créditos de RunningHub · actualizado a las " + lastAccount.ToString("HH:mm") + " · clic para actualizar");
				FinishCostCheck(now);
			}
			catch (RHException ex)
			{
				if (!base.IsDisposed && manual && job == null)
				{
					SetStatus("No se pudieron leer los créditos: " + ex.Message, error: true);
				}
				FinishCostCheck(null);
			}
			finally
			{
				accountBusy = false;
				if (!base.IsDisposed)
				{
					header.Reload.Stop(ok);
				}
			}
			if (!base.IsDisposed)
			{
				RenderAccount();
			}
		}

		private void FinishCostCheck(double? now)
		{
			if (pendingCost == null)
			{
				return;
			}
			Tuple<string, int, double?, string> tuple = pendingCost;
			if (now.HasValue && tuple.Item3.HasValue && now.Value < tuple.Item3.Value)
			{
				double num = Math.Round(tuple.Item3.Value - now.Value, 2);
				Refine.PushMeasure(cfg, "cost_history", tuple.Item1, num);
				try
				{
					Refine.SaveConfig(cfg);
				}
				catch (Exception)
				{
				}
				Refine.UpdateHistory(tuple.Item4, "cost", (Math.Abs(num - Math.Round(num)) < 0.005) ? ((object)(long)Math.Round(num)) : ((object)num));
				Refine.UpdateHistory(tuple.Item4, "cost_unit", "credits");
				if (resultPath == tuple.Item4)
				{
					lblMeta.Text = MetaText(lastSeed, jobTag, lastRun, Refine.FmtCredits(num) + " créditos");
				}
				pendingCost = null;
				UpdateGoHint();
			}
			else if (tuple.Item2 < 3)
			{
				pendingCost = Tuple.Create(tuple.Item1, tuple.Item2 + 1, tuple.Item3, tuple.Item4);
				Timer t = new Timer
				{
					Interval = 6000
				};
				t.Tick += delegate
				{
					t.Stop();
					t.Dispose();
					if (!base.IsDisposed)
					{
						RefreshAccount();
					}
				};
				t.Start();
			}
			else
			{
				pendingCost = null;
			}
		}

		public bool OpenAccount(int step)
		{
			ShowTab("cuenta");
			pAccount.FocusStep(step);
			return Refine.Str(cfg, "api_key").Length > 0;
		}

		public void OpenSettings()
		{
			using (SettingsForm settingsForm = new SettingsForm(cfg))
			{
				if (settingsForm.ShowDialog(this) == DialogResult.OK)
				{
					cfg = settingsForm.Result;
					try
					{
						Refine.SaveConfig(cfg);
					}
					catch (Exception)
					{
					}
					pAccount.Load(cfg);
					RefreshAll();
					RefreshAccount();
					SetStatus("Ajustes guardados.");
				}
			}
		}

		public void KeepSeed(int? seed)
		{
			if (seed.HasValue)
			{
				SeedValue = seed.Value;
				seedMode.Group.Value = "fixed";
				SetStatus($"Variación {seed.Value} fijada: el próximo render la repetirá.");
			}
		}

		public void UseBaseImage(string path)
		{
			UsePicked(site: false, path, pasted: false);
			SetStatus("Imagen base cargada desde el historial.");
		}

		private void OpenBig()
		{
			if (!compare.Empty)
			{
				new BigCompareForm(compare.Before, compare.After, (resultPath != null) ? Path.GetFileName(resultPath) : "Imagen base", compare.Mode).Show(this);
			}
		}

		private static bool Writable(string dir)
		{
			try
			{
				Directory.CreateDirectory(dir);
				string path = Path.Combine(dir, ".refine_" + Guid.NewGuid().ToString("N").Substring(0, 8));
				File.WriteAllText(path, "");
				File.Delete(path);
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private string OutputFolder()
		{
			outputNote = "";
			string text = Refine.Str(cfg, "output_dir");
			if (text.Length > 0)
			{
				if (Writable(text))
				{
					return text;
				}
				outputNote = "No se puede escribir en tu carpeta de salida; ";
			}
			if (host.ProjectDir.Length > 0)
			{
				string text2 = Path.Combine(host.ProjectDir, "Refine_AI_Renders");
				if (Writable(text2))
				{
					return text2;
				}
				outputNote = "La carpeta del proyecto está protegida; ";
			}
			string text3 = Path.Combine(Refine.DocumentsDir, "Refine_AI_Renders");
			if (Writable(text3))
			{
				if (outputNote.Length > 0)
				{
					outputNote += "el render se guarda en Documentos\\Refine_AI_Renders.";
				}
				return text3;
			}
			string text4 = Path.Combine(Refine.TmpDir, "renders");
			Directory.CreateDirectory(text4);
			outputNote = outputNote + "el render se guarda en " + text4 + ".";
			return text4;
		}

		private string OutputPath(string tag)
		{
			string text = OutputFolder();
			string text2 = ((host.ProjectName.Length > 0) ? host.ProjectName : "sin_titulo");
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				text2 = text2.Replace(oldChar, '_');
			}
			string text3 = Path.Combine(text, string.Format("{0}_{1}_{2}", text2, tag, DateTime.Now.ToString("yyyyMMdd_HHmmss")));
			string text4 = text3;
			int num = 2;
			while (File.Exists(text4 + ".png") || File.Exists(text4 + "_flujo.json") || Directory.GetFiles(text, Path.GetFileName(text4) + "_base.*").Length != 0)
			{
				text4 = text3 + "_" + num;
				num++;
			}
			return text4 + ".png";
		}

		private void Safe(Action a)
		{
			try
			{
				a();
			}
			catch (Exception ex)
			{
				if (job == null || job.Cancelled)
				{
					SetBusy(busy: false);
				}
				SetStatus("No se pudo completar: " + ex.Message, error: true);
			}
		}

		public void Generate()
		{
			if (job != null)
			{
				return;
			}
			if (Refine.Str(cfg, "api_key").Length == 0)
			{
				SetStatus("Conecta tu cuenta de RunningHub para empezar.");
				if (!OpenAccount(3))
				{
					return;
				}
			}
			if (Refine.Str(cfg, "workflow_id").Length == 0 && Refine.Str(cfg, "app_id").Length == 0)
			{
				SetStatus("Falta el Workflow ID de tu flujo: súbelo a tu workspace de RunningHub y pega su ID en Cuenta.");
				OpenAccount(4);
				return;
			}
			SaveUi();
			if (rbView.Checked && (capturePath == null || !File.Exists(capturePath)))
			{
				DoCapture(delegate
				{
					Generate();
				});
				return;
			}
			bool sitePhotoOn = SitePhotoOn;
			string path;
			string sitePath;
			try
			{
				if (rbFile.Checked)
				{
					path = txtFile.Text.Trim();
					if (!File.Exists(path))
					{
						SetStatus("Elige una imagen válida.");
						return;
					}
				}
				else
				{
					path = capturePath;
				}
				path = Util.ShrinkIfNeeded(path);
				if (chkSite.Checked && !sitePhotoOn)
				{
					SetStatus("Elige la foto del lugar o desmarca «Usar una foto real del lugar».");
					return;
				}
				sitePath = (sitePhotoOn ? Util.ShrinkIfNeeded(txtSite.Text.Trim()) : Util.NoSiteImage());
			}
			catch (RHException ex)
			{
				SetStatus(ex.Message, error: true);
				return;
			}
			string text = res.Group.Value ?? "2K";
			double? num = Refine.AvgCost(cfg, text);
			if (coins.HasValue && num.HasValue && coins.Value < num.Value && MessageBox.Show(this, $"Te quedan {Refine.FmtCredits(coins.Value)} créditos y un render {text} cuesta unos {Refine.FmtCredits(num.Value)}. Puede que no alcance.\n¿Generar de todos modos?", "Pocos créditos", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
			{
				SetStatus("Cancelado. Puedes recargar créditos en RunningHub.");
				return;
			}
			int num2 = ((seedMode.Group.Value == "fixed") ? SeedValue : new Random().Next(1, 1000000));
			lastSeed = num2;
			string text2 = OutputPath($"{text}_v{num2}");
			beforePath = Path.Combine(Path.GetDirectoryName(text2), Path.GetFileNameWithoutExtension(text2) + "_base" + Path.GetExtension(path).ToLowerInvariant());
			try
			{
				File.Copy(path, beforePath, overwrite: true);
			}
			catch (Exception)
			{
				beforePath = path;
			}
			jobTag = text;
			jobPrompt = CurrentPrompt();
			jobContext = (sitePhotoOn ? "foto" : (chkCtx.Checked ? ctx.Value : "ninguno"));
			jobHour = CurrentHour;
			job = new RenderJob(new Dictionary<string, object>(cfg), path, jobPrompt, Refine.Str(cfg, "scale_" + text.ToLowerInvariant()), text2, num2, sitePath, sitePhotoOn, this);
			compare.SetImages(Util.LoadImage(beforePath), null);
			SyncView();
			lblMeta.Text = "";
			HideError();
			SetBusy(busy: true);
			ShowBanner("queue", "Enviando a RunningHub", "Subiendo la imagen…", 0.02f);
			SetState("queue");
			Run(job);
		}

		private async void Run(RenderJob j)
		{
			string result = null;
			string error = null;
			try
			{
				result = await j.RunAsync();
			}
			catch (OperationCanceledException)
			{
				error = "Cancelado";
			}
			catch (RHException ex2)
			{
				error = ex2.Message;
			}
			catch (Exception ex3)
			{
				error = "Error inesperado: " + ex3.Message;
			}
			if (base.IsDisposed)
			{
				return;
			}
			BeginInvoke((Action)delegate
			{
				if (error != null)
				{
					OnFail(error, j);
				}
				else
				{
					OnDone(result);
				}
			});
		}

		private void SetBusy(bool busy)
		{
			btnGo.Text = (busy ? "Cancelar" : "Generar render");
			btnGo.Busy = busy;
			if (busy)
			{
				tick.Start();
			}
			else
			{
				job = null;
				tick.Stop();
				phase = null;
				compare.ShowBusy(on: false);
			}
			RefreshAll();
			RenderAccount();
		}

		private void OnFail(string msg, RenderJob j)
		{
			SetBusy(busy: false);
			if (msg == "Cancelado")
			{
				SetStatus("Cancelado");
				SetState("");
				return;
			}
			SetStatus("Error · el render no se generó", error: true);
			SetState("error");
			List<string> list = new List<string>
			{
				"Refine AI.ken " + Refine.Version + " · " + host.HostName,
				msg
			};
			if (j != null && j.TaskId != null)
			{
				list.Add("Tarea: " + j.TaskId);
				if (j.SentNodes != null)
				{
					list.Add("Nodos enviados: " + string.Join(", ", j.SentNodes.ToArray()));
				}
			}
			if (j != null && j.Failure != null)
			{
				string text = MiniJson.Serialize(j.Failure);
				list.Add((text.Length > 6000) ? text.Substring(0, 6000) : text);
			}
			errDetail = string.Join("\n", list.ToArray());
			Refine.LogEvent("Error: " + msg);
			compare.ShowError(msg);
			btnGo.Text = "Reintentar";
			lastError = msg;
		}

		private static string MetaText(int? seed, string tag, int run, string cost)
		{
			List<string> list = new List<string>();
			if (seed.HasValue)
			{
				int? num = seed;
				list.Add("Variación " + num);
			}
			if (!string.IsNullOrEmpty(tag))
			{
				list.Add(tag);
			}
			if (run > 0)
			{
				list.Add(Refine.FmtSecs(run));
			}
			if (!string.IsNullOrEmpty(cost))
			{
				list.Add(cost);
			}
			return string.Join(" · ", list.ToArray());
		}

		private void OnDone(string path)
		{
			RenderJob renderJob = job;
			SetBusy(busy: false);
			resultPath = path;
			string text = string.Join(" ", new string[2] { renderJob.Note, outputNote }.Where((string x) => !string.IsNullOrEmpty(x)).ToArray());
			SetStatus("Listo · " + Path.GetFileName(path) + ((text.Length > 0) ? ("  ·  " + text) : ""));
			SetState("done");
			compare.SetImages(beforePath, path);
			viewSeg.Group.Value = "compare";
			compare.Mode = "compare";
			SyncView();
			FlatBtn flatBtn = btnOpen;
			bool enabled = (btnFolder.Enabled = true);
			flatBtn.Enabled = enabled;
			coinsBefore = renderJob.CoinsBefore;
			if (coinsBefore.HasValue)
			{
				pendingCost = Tuple.Create(jobTag, 0, coinsBefore, path);
			}
			int num = (int)renderJob.QueueSecs;
			int num2 = (lastRun = (int)renderJob.RunSecs);
			if (num2 > 0)
			{
				Refine.PushMeasure(cfg, "time_history", jobTag, num2);
				try
				{
					Refine.SaveConfig(cfg);
				}
				catch (Exception)
				{
				}
			}
			Refine.AddHistory(new Dictionary<string, object>
			{
				{
					"time",
					DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
				},
				{ "result", path },
				{ "base", beforePath },
				{ "res", jobTag },
				{
					"seed",
					(long)lastSeed.Value
				},
				{ "prompt", jobPrompt },
				{
					"queue",
					(long)num
				},
				{
					"run",
					(long)num2
				},
				{
					"scene",
					(host.ProjectName.Length > 0) ? host.ProjectName : "sin_titulo"
				},
				{ "context", jobContext },
				{
					"hour",
					jobHour.HasValue ? ((object)(long)jobHour.Value) : null
				},
				{ "app", host.HostName }
			});
			lblMeta.Text = MetaText(lastSeed, jobTag, num2, null);
			tips.SetToolTip(lblMeta, (num >= 5) ? ("Esperó " + Refine.FmtSecs(num) + " en cola") : "");
			RefreshAll();
			if (pHistory.Visible)
			{
				pHistory.Reload();
			}
			RefreshAccount();
		}

		public void ShowRecord(Dictionary<string, object> r)
		{
			string path = Refine.Str(r, "result");
			if (File.Exists(path))
			{
				resultPath = path;
				beforePath = (File.Exists(Refine.Str(r, "base")) ? Refine.Str(r, "base") : null);
				compare.SetImages(beforePath, resultPath);
				SyncView();
				FlatBtn flatBtn = btnOpen;
				bool enabled = (btnFolder.Enabled = true);
				flatBtn.Enabled = enabled;
				string cost = Refine.CostText(r);
				lblMeta.Text = MetaText(Refine.ParseInt(r.ContainsKey("seed") ? r["seed"] : null), Refine.Str(r, "res"), Refine.ParseInt(r.ContainsKey("run") ? r["run"] : null).GetValueOrDefault(), cost);
				if (job == null)
				{
					SetState("done");
					HideError();
					SetStatus(Path.GetFileName(path));
					tips.SetToolTip(lblStatus, Refine.Str(r, "prompt"));
				}
			}
		}

		private void LoadLastResult()
		{
			FlatBtn flatBtn = btnOpen;
			bool enabled = (btnFolder.Enabled = false);
			flatBtn.Enabled = enabled;
			foreach (Dictionary<string, object> item in Refine.LoadHistory())
			{
				if (File.Exists(Refine.Str(item, "result")))
				{
					ShowRecord(item);
					lastSeed = Refine.ParseInt(item.ContainsKey("seed") ? item["seed"] : null);
					SetStatus("Última generación · " + Path.GetFileName(Refine.Str(item, "result")));
					break;
				}
			}
			if (resultPath == null && !rbFile.Checked && capturePath != null)
			{
				compare.SetImages(Util.LoadImage(capturePath), null);
			}
			SyncView();
			RefreshAll();
		}

		public void OnProgress(string text)
		{
			if (base.IsDisposed)
			{
				return;
			}
			BeginInvoke((Action)delegate
			{
				if (job != null)
				{
					SetStatus(text.Split('\n')[0]);
				}
			});
		}

		public void OnPhase(string state, int q, int r)
		{
			if (!base.IsDisposed)
			{
				BeginInvoke((Action)delegate
				{
					ShowPhase(state, q, r);
				});
			}
		}

		private void ShowBanner(string kind, string title, string text, float progress)
		{
			compare.BusyKind = kind;
			compare.BusyTitle = title;
			compare.BusyText = text;
			compare.BusyProgress = progress;
			compare.ShowBusy(on: true);
		}

		private void ShowPhase(string state, int q, int r)
		{
			if (job == null)
			{
				return;
			}
			switch (state)
			{
			case "QUEUED":
			case "WAIT_SLOT":
				if (state == "WAIT_SLOT")
				{
					ShowBanner("queue", "Esperando turno en tu cuenta", "Tienes otra tarea en curso en RunningHub; esta se enviará cuando termine.", 0.04f);
				}
				else
				{
					ShowBanner("queue", "En cola en RunningHub", "Esperando una máquina libre. Empieza solo.", 0.05f);
				}
				SetState("queue");
				SetStatus("En espera · tu render está en cola");
				phase = Tuple.Create("queue", (double)q, DateTime.Now);
				break;
			case "RUNNING":
				ShowBanner("run", "Generando", (q >= 5) ? ("Esperó " + Refine.FmtSecs(q) + " en cola.") : "Sin espera en cola.", 0.08f);
				SetState("run");
				SetStatus("Generando…");
				phase = Tuple.Create("run", (double)r, DateTime.Now);
				break;
			case "DONE":
				compare.ShowBusy(on: false);
				phase = null;
				break;
			}
			TickPhase();
		}

		private void TickPhase()
		{
			if (phase == null)
			{
				return;
			}
			double num = phase.Item2 + (DateTime.Now - phase.Item3).TotalSeconds;
			if (phase.Item1 == "queue")
			{
				compare.BusyTime = Refine.FmtSecs(num);
			}
			else
			{
				double? num2 = Refine.AvgTime(cfg, jobTag ?? "2K");
				if (num2.HasValue)
				{
					compare.BusyTime = Refine.FmtSecs(num) + " / ~" + Refine.FmtSecs(num2.Value);
					compare.BusyProgress = (float)Math.Min(0.98, 0.08 + num / num2.Value * 0.9);
				}
				else
				{
					compare.BusyTime = Refine.FmtSecs(num);
					compare.BusyProgress = -1f;
				}
			}
			compare.Invalidate();
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			SaveUi();
			if (job != null)
			{
				if (MessageBox.Show(this, "Hay un render en curso. Si cierras el panel se cancelará.\n¿Cerrar de todos modos?", "Refine AI.ken", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
				{
					e.Cancel = true;
					return;
				}
				job.Cancel();
			}
			tick.Stop();
			base.OnFormClosing(e);
		}

		public void TestReloadCredits()
		{
			header.Reload.PerformClick();
		}

		public void TestSet(string context, bool hourOn, int hour, string extra, string resTag, bool fixedSeed, int seed, bool fileSource, string file, bool siteOn, string siteFile)
		{
			ctx.Value = context;
			chkHour.Checked = hourOn;
			dial.Hour = hour;
			txtExtra.Text = extra;
			res.Group.Value = resTag;
			seedMode.Group.Value = (fixedSeed ? "fixed" : "random");
			SeedValue = seed;
			if (fileSource)
			{
				rbFile.Checked = true;
			}
			else
			{
				rbView.Checked = true;
			}
			txtFile.Text = file ?? "";
			txtSite.Text = siteFile ?? "";
			chkSite.Checked = siteOn;
			RefreshAll();
		}

		public void TestCapture()
		{
			DoCapture(null);
		}

		public void ScrollToEnd()
		{
			createScroll.ScrollToEnd();
		}

		public void TestCtrlV()
		{
			OnKey(this, new KeyEventArgs(Keys.V | Keys.Control));
		}

		public void TestOpenCards(bool open)
		{
			Card[] array = new Card[4] { cBase, cCtx, cHour, cPrompt };
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Open = open;
			}
		}

		public void TestView(string mode)
		{
			viewSeg.Group.Value = mode;
		}

		public void TestOption(string key, bool on)
		{
			foreach (Tuple<CaptureOption, CheckItem> optItem in optItems)
			{
				if (optItem.Item1.Key == key)
				{
					optItem.Item2.Checked = on;
				}
			}
		}

		public bool OptionShownEnabled(string key)
		{
			return optItems.Any((Tuple<CaptureOption, CheckItem> t) => t.Item1.Key == key && t.Item2.Enabled);
		}

		[DllImport("user32.dll")]
		private static extern uint GetClipboardSequenceNumber();

		private static uint ClipSeq()
		{
			if (ClipSeqOverride != null)
			{
				return ClipSeqOverride();
			}
			if (clipBroken)
			{
				return 0u;
			}
			try
			{
				return GetClipboardSequenceNumber();
			}
			catch (Exception)
			{
				clipBroken = true;
				return 0u;
			}
		}

		private FlatBtn BuildWebButton()
		{
			btnWeb = new FlatBtn(BtnKind.Ghost, "Generar en la web · créditos gratis");
			btnWeb.Height = Theme.Px(32f);
			btnWeb.Click += delegate
			{
				Safe(delegate
				{
					if (web != null)
					{
						CancelWeb();
					}
					else
					{
						StartWeb();
					}
				});
			};
			tips.SetToolTip(btnWeb, "Con la API solo se gastan créditos pagados. En la web de RunningHub también sirven los gratuitos:\nel panel arma tu flujo ya configurado, abre RunningHub y trae el render de la vista previa (sin marca de agua).");
			webTimer.Tick += delegate
			{
				PollWeb();
			};
			base.FormClosed += delegate
			{
				webTimer.Stop();
			};
			return btnWeb;
		}

		private void BuildWebGuide(Panel viewer)
		{
			FlatBtn flatBtn = new FlatBtn(BtnKind.Square, "", "close")
			{
				IconSize = 12f
			};
			flatBtn.Click += delegate
			{
				CancelWeb();
			};
			tips.SetToolTip(flatBtn, "Cancelar");
			webGuide = new Card("WEB", "Créditos gratis en RunningHub", collapsible: false, chevron: false, opened: true, flatBtn)
			{
				Visible = false
			};
			viewer.Controls.Add(webGuide);
			viewer.Layout += delegate
			{
				PlaceWebGuide();
			};
			compare.Resize += delegate
			{
				PlaceWebGuide();
			};
		}

		private void PlaceWebGuide()
		{
			if (webGuide != null && webGuide.Visible)
			{
				int num = Math.Max(Theme.Px(280f), Math.Min(Theme.Px(480f), compare.Width - Theme.Px(32f)));
				int num2 = webGuide.MeasureHeight(num);
				webGuide.SetBounds(compare.Left + Theme.Px(16f), Math.Max(compare.Top + Theme.Px(8f), compare.Bottom - num2 - Theme.Px(16f)), num, num2);
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					float num3 = Theme.Pf(12f) * 2f;
					graphicsPath.AddArc(0f, 0f, num3, num3, 180f, 90f);
					graphicsPath.AddArc((float)num - num3 - 1f, 0f, num3, num3, 270f, 90f);
					graphicsPath.AddArc((float)num - num3 - 1f, (float)num2 - num3 - 1f, num3, num3, 0f, 90f);
					graphicsPath.AddArc(0f, (float)num2 - num3 - 1f, num3, num3, 90f, 90f);
					graphicsPath.CloseFigure();
					Region region = webGuide.Region;
					webGuide.Region = new Region(graphicsPath);
					region?.Dispose();
				}
				webGuide.BringToFront();
			}
		}

		private FlatBtn GuideBtn(string text, Action click)
		{
			FlatBtn flatBtn = new FlatBtn(BtnKind.Ghost, text)
			{
				BackColor = Theme.Surf
			};
			if (click != null)
			{
				flatBtn.Click += delegate
				{
					Safe(click);
				};
			}
			return flatBtn;
		}

		private Control Step(string text, params FlatBtn[] buttons)
		{
			TextBlock textBlock = new TextBlock(text, 12f, Theme.Soft)
			{
				BackColor = Theme.Surf
			};
			if (buttons.Length == 0)
			{
				return textBlock;
			}
			HRow hRow = new HRow(textBlock)
			{
				Grow = textBlock,
				Gap = 8,
				BackColor = Theme.Surf
			};
			foreach (FlatBtn value in buttons)
			{
				hRow.Controls.Add(value);
			}
			return hRow;
		}

		private void ClearGuide()
		{
			VStack body = webGuide.Body;
			foreach (Control control in body.Controls)
			{
				control.Dispose();
			}
			body.Controls.Clear();
			body.Gap = 9;
		}

		private void FillWebGuide()
		{
			ClearGuide();
			VStack body = webGuide.Body;
			if (!web.Ready)
			{
				body.Controls.Add(new TextBlock("Preparando tu flujo: subiendo la imagen a tu espacio de RunningHub (no gasta créditos)…", 12f, Theme.Muted)
				{
					Dot = Theme.Amber,
					BackColor = Theme.Surf
				});
				body.Controls.Add(new HRow(GuideBtn("Cancelar", CancelWeb))
				{
					Gap = 6,
					BackColor = Theme.Surf
				});
				return;
			}
			int num = 1;
			body.Controls.Add(new TextBlock("Con la API solo se gastan créditos pagados; en la web también sirven los gratuitos. En la pestaña de RunningHub que se abrió:", 12f, Theme.Muted)
			{
				BackColor = Theme.Surf
			});
			FlatBtn flatBtn = GuideBtn("Arrastrar flujo", null);
			flatBtn.MouseDown += delegate(object s, MouseEventArgs e)
			{
				if (e.Button == MouseButtons.Left && web != null)
				{
					Safe(delegate
					{
						DoDragDrop(new DataObject(DataFormats.FileDrop, new string[1] { web.Flow }), DragDropEffects.Copy);
					});
				}
			};
			tips.SetToolTip(flatBtn, "Arrastra este botón hasta el lienzo de RunningHub");
			body.Controls.Add(Step(num++ + ". Arrastra el flujo listo al lienzo de RunningHub" + (web.Uploaded ? " (ya trae tu imagen, prompt, hora y escala)." : "."), flatBtn, GuideBtn("Mostrar archivo", delegate
			{
				ShowInFolder(web.Flow);
			})));
			if (!web.Uploaded)
			{
				body.Controls.Add(Step(num++ + ". Haz clic en el nodo «IMAGEN» y pulsa Ctrl+V.", GuideBtn("Copiar imagen", delegate
				{
					CopyImage(web.Src, "Imagen copiada: pégala en el nodo «IMAGEN».");
				})));
				if (web.SiteReal)
				{
					body.Controls.Add(Step(num++ + ". Haz clic en «FOTO DEL LUGAR» y pega la foto.", GuideBtn("Copiar foto", delegate
					{
						CopyImage(web.Site, "Foto del lugar copiada: pégala en «FOTO DEL LUGAR».");
					})));
				}
			}
			body.Controls.Add(Step(num++ + ". Pulsa Run."));
			body.Controls.Add(Step(num++ + ". En el nodo naranja «SIN MARCA»: clic derecho > Open Image y, en la pestaña que se abre, clic derecho > Copiar imagen (o Guardar imagen). La traigo sola al comparador."));
			body.Controls.Add(new TextBlock("Esperando el render (Descargas o portapapeles)…", 12f, Theme.Muted)
			{
				Dot = Theme.Amber,
				BackColor = Theme.Surf
			});
			body.Controls.Add(new HRow(GuideBtn("Abrir RunningHub", delegate
			{
				Util.Open(WebRun.WorkflowUrl(cfg));
			}), GuideBtn("Elegir el render…", PickWebResult), GuideBtn("Cancelar", CancelWeb))
			{
				Gap = 6,
				BackColor = Theme.Surf
			});
		}

		private static void ShowInFolder(string path)
		{
			try
			{
				Process.Start("explorer.exe", "/select,\"" + path + "\"");
			}
			catch (Exception)
			{
				Util.Open(Path.GetDirectoryName(path));
			}
		}

		private bool CopyImage(string path, string ok)
		{
			try
			{
				using (Bitmap bitmap = Util.LoadImage(path) as Bitmap)
				{
					if (bitmap == null)
					{
						SetStatus("No se pudo copiar la imagen: " + Path.GetFileName(path), error: true);
						return false;
					}
					DataObject dataObject = new DataObject();
					dataObject.SetImage(bitmap);
					MemoryStream memoryStream = new MemoryStream();
					bitmap.Save(memoryStream, ImageFormat.Png);
					dataObject.SetData("PNG", autoConvert: false, memoryStream);
					dataObject.SetFileDropList(new StringCollection { path });
					try
					{
						Clipboard.SetDataObject(dataObject, copy: true, 5, 100);
					}
					catch (Exception)
					{
						Clipboard.SetImage(bitmap);
					}
				}
			}
			catch (Exception)
			{
				SetStatus("No se pudo copiar la imagen al portapapeles: pulsa «Copiar imagen» otra vez.", error: true);
				return false;
			}
			if (web != null)
			{
				web.ClipSeq = ClipSeq();
			}
			SetStatus(ok);
			return true;
		}

		public void StartWeb()
		{
			if (job != null)
			{
				SetStatus("Espera a que termine el render en curso.");
				return;
			}
			if (Refine.Str(cfg, "workflow_id").Trim().Length == 0)
			{
				SetStatus("Falta el Workflow ID de tu flujo: súbelo a tu workspace de RunningHub y pega su ID en Cuenta.");
				OpenAccount(4);
				return;
			}
			SaveUi();
			if (rbView.Checked && (capturePath == null || !File.Exists(capturePath)))
			{
				DoCapture(delegate
				{
					StartWeb();
				});
				return;
			}
			bool sitePhotoOn = SitePhotoOn;
			string text;
			if (rbFile.Checked)
			{
				text = txtFile.Text.Trim();
				if (!File.Exists(text))
				{
					SetStatus("Elige una imagen válida.");
					return;
				}
			}
			else
			{
				text = capturePath;
			}
			if (chkSite.Checked && !sitePhotoOn)
			{
				SetStatus("Elige la foto del lugar o desmarca «Usar una foto real del lugar».");
				return;
			}
			string site = (sitePhotoOn ? txtSite.Text.Trim() : null);
			string text2 = res.Group.Value ?? "2K";
			string text3 = OutputPath(text2 + "_web");
			beforePath = Path.Combine(Path.GetDirectoryName(text3), Path.GetFileNameWithoutExtension(text3) + "_base" + Path.GetExtension(text).ToLowerInvariant());
			try
			{
				File.Copy(text, beforePath, overwrite: true);
			}
			catch (Exception)
			{
				beforePath = text;
			}
			int num = ((seedMode.Group.Value == "fixed") ? SeedValue : new Random().Next(1, 1000000));
			web = new WebSession
			{
				Src = text,
				Site = site,
				SiteReal = sitePhotoOn,
				Tag = text2,
				Prompt = CurrentPrompt(),
				Dest = text3,
				Seed = num,
				Context = (sitePhotoOn ? "foto" : (chkCtx.Checked ? ctx.Value : "ninguno")),
				Hour = CurrentHour,
				Scale = Refine.Str(cfg, "scale_" + text2.ToLowerInvariant()),
				Flow = Path.Combine(Path.GetDirectoryName(text3), Path.GetFileNameWithoutExtension(text3) + "_flujo.json"),
				Watcher = new DownloadWatcher(WebRun.DownloadsDir(), DateTime.Now),
				Started = DateTime.Now,
				ClipSeq = ClipSeq()
			};
			lastSeed = num;
			resultPath = null;
			compare.SetImages(Util.LoadImage(beforePath), null);
			SyncView();
			lblMeta.Text = "";
			HideError();
			FillWebGuide();
			webGuide.Visible = true;
			PlaceWebGuide();
			btnWeb.Text = "Cancelar (web)";
			btnGo.Enabled = false;
			SetState("queue");
			SetStatus("Preparando tu flujo para RunningHub…");
			PrepareWeb(web);
		}

		private async void PrepareWeb(WebSession w)
		{
			string image = null;
			string text = null;
			string note = null;
			if (Refine.Str(cfg, "api_key").Length > 0)
			{
				try
				{
					RunningHubClient client = new RunningHubClient(Refine.Str(cfg, "api_key"), Refine.Str(cfg, "base_url"));
					string path = Util.ShrinkIfNeeded(w.Src);
					image = await client.UploadImage(path);
					text = await client.UploadImage(w.SiteReal ? Util.ShrinkIfNeeded(w.Site) : Util.NoSiteImage());
				}
				catch (Exception ex)
				{
					image = null;
					text = null;
					note = ex.Message;
				}
			}
			else
			{
				note = "sin cuenta conectada";
			}
			if (base.IsDisposed || web != w)
			{
				return;
			}
			try
			{
				string text2 = WebFlow.TemplateOverride ?? WebFlow.WebTemplate(AccountPage.FlowPath());
				if (!File.Exists(text2))
				{
					throw new RHException("No encuentro el flujo de Refine AI.ken (" + text2 + "): reinstala el plugin.");
				}
				WebFlow.Save(WebFlow.Build(text2, cfg, w.Prompt, w.Scale, w.Seed, image, text), w.Flow);
			}
			catch (Exception ex2)
			{
				EndWeb();
				SetState("error");
				SetStatus("No se pudo preparar el flujo: " + ex2.Message, error: true);
				return;
			}
			w.Uploaded = image != null && text != null;
			w.Ready = true;
			Refine.LogEvent("Web: flujo listo " + w.Flow + (w.Uploaded ? (" · imágenes " + image + ", " + text) : (" · sin subir imágenes (" + note + ")")));
			if (!w.Uploaded)
			{
				CopyImage(w.Src, "Flujo listo · la imagen va con Ctrl+V (no se pudo subir: " + note + ").");
			}
			else
			{
				SetStatus("Flujo listo · arrástralo a RunningHub y pulsa Run.");
			}
			w.ClipSeq = ClipSeq();
			FillWebGuide();
			PlaceWebGuide();
			ShowInFolder(w.Flow);
			Util.Open(WebRun.WorkflowUrl(cfg));
			webTimer.Start();
		}

		private void EndWeb()
		{
			webTimer.Stop();
			web = null;
			if (webGuide != null)
			{
				webGuide.Visible = false;
				ClearGuide();
			}
			if (btnWeb != null)
			{
				btnWeb.Text = "Generar en la web · créditos gratis";
			}
			btnGo.Enabled = true;
			RefreshAll();
		}

		public void CancelWeb()
		{
			if (web != null)
			{
				EndWeb();
				SetState("");
				SetStatus("Generación en la web cancelada.");
			}
		}

		private void PollWeb()
		{
			if (web == null || !web.Ready)
			{
				if (web == null)
				{
					webTimer.Stop();
				}
				return;
			}
			string f = web.Watcher.Poll();
			if (f != null)
			{
				Safe(delegate
				{
					ImportWebResult(f);
				});
				return;
			}
			uint num = ClipSeq();
			if (num == 0 || num == web.ClipSeq)
			{
				return;
			}
			web.ClipSeq = num;
			Safe(delegate
			{
				Image image = null;
				try
				{
					image = ((ClipImageOverride != null) ? ClipImageOverride() : (Clipboard.ContainsImage() ? Clipboard.GetImage() : null));
				}
				catch (Exception)
				{
					image = null;
				}
				if (image != null)
				{
					string text = Path.Combine(Refine.TmpDir, "web_copiada_" + DateTime.Now.ToString("HHmmss_fff") + ".png");
					using (image)
					{
						image.Save(text, ImageFormat.Png);
					}
					ImportWebResult(text);
				}
			});
		}

		private void PickWebResult()
		{
			using (OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Elegir el render descargado de RunningHub",
				Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.webp",
				InitialDirectory = ((web != null) ? web.Watcher.Dir : "")
			})
			{
				if (openFileDialog.ShowDialog(this) == DialogResult.OK)
				{
					ImportWebResult(openFileDialog.FileName);
				}
			}
		}

		public void ImportWebResult(string file)
		{
			if (web != null)
			{
				WebSession webSession = web;
				string text = Path.GetExtension(file).ToLowerInvariant();
				string text2 = Path.ChangeExtension(webSession.Dest, (text.Length > 0) ? text : ".png");
				File.Copy(file, text2, overwrite: true);
				EndWeb();
				resultPath = text2;
				jobTag = webSession.Tag;
				lastSeed = webSession.Seed;
				Image image = Util.LoadImage(text2);
				compare.SetImages(Util.LoadImage(beforePath), image);
				viewSeg.Group.Value = "compare";
				compare.Mode = "compare";
				SyncView();
				FlatBtn flatBtn = btnOpen;
				bool enabled = (btnFolder.Enabled = true);
				flatBtn.Enabled = enabled;
				SetState("done");
				SetStatus("Listo · " + Path.GetFileName(text2) + "  ·  generado en la web de RunningHub" + ((image == null) ? " (este formato no se puede mostrar aquí: ábrelo con el botón de imagen)" : ""));
				Refine.AddHistory(new Dictionary<string, object>
				{
					{
						"time",
						DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
					},
					{ "result", text2 },
					{ "base", beforePath },
					{ "res", webSession.Tag },
					{
						"seed",
						(long)webSession.Seed
					},
					{ "prompt", webSession.Prompt },
					{
						"scene",
						(host.ProjectName.Length > 0) ? host.ProjectName : "sin_titulo"
					},
					{ "context", webSession.Context },
					{
						"hour",
						webSession.Hour.HasValue ? ((object)(long)webSession.Hour.Value) : null
					},
					{ "app", host.HostName },
					{ "via", "web" }
				});
				Refine.LogEvent("Web: render traído de " + file);
				lblMeta.Text = MetaText(webSession.Seed, webSession.Tag, 0, "web · créditos gratis");
				tips.SetToolTip(lblMeta, "");
				RefreshAll();
				if (pHistory.Visible)
				{
					pHistory.Reload();
				}
				RefreshAccount();
			}
		}

		public void TestStartWeb()
		{
			btnWeb.PerformClick();
		}

		public void TestPollWeb()
		{
			PollWeb();
		}
	}
}
