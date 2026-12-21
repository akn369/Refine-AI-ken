using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class AccountPage : Panel
	{
		private static readonly Regex KeyRe = new Regex("^[A-Za-z0-9_\\-]{20,80}$");

		private readonly PanelForm panel;

		private Dictionary<string, object> cfg = new Dictionary<string, object>();

		private readonly InputBox key;

		private readonly InputBox wf;

		private readonly InputBox server;

		private readonly TextBlock msg;

		private readonly FlatBtn ok;

		private readonly FlatBtn eye;

		public string Message => msg.Text;

		public event Action Saved;

		public AccountPage(PanelForm panel)
		{
			AccountPage accountPage = this;
			this.panel = panel;
			BackColor = Theme.Bg;
			VStack vStack = new VStack
			{
				Gap = 10,
				Pad = new Padding(14, 14, 6, 14),
				BackColor = Theme.Bg
			};
			vStack.Controls.Add(new TextBlock("Cuenta de RunningHub", 15f, Theme.Text, head: true));
			vStack.Controls.Add(new TextBlock("Solo se hace una vez y sirve en 3ds Max, SketchUp, Revit y Archicad. Tus créditos siguen en RunningHub: el plugin solo usa tu API key para enviar los renders."));
			WrapRow wrapRow = new WrapRow
			{
				Gap = 12,
				LineGap = 6,
				BackColor = Theme.Bg
			};
			string[][] array = new string[3][]
			{
				new string[2] { "Abrir RunningHub", "site_url" },
				new string[2] { "Ver mi API key", "api_key_url" },
				new string[2] { "Abrir mi workspace", "workspace_url" }
			};
			foreach (string[] array2 in array)
			{
				FlatBtn flatBtn = new FlatBtn(BtnKind.Link, array2[0]);
				string k = array2[1];
				flatBtn.Click += delegate
				{
					Util.Open((Refine.Str(accountPage.cfg, k).Length > 0) ? Refine.Str(accountPage.cfg, k) : Refine.Str(accountPage.cfg, "site_url"));
				};
				wrapRow.Controls.Add(flatBtn);
			}
			vStack.Controls.Add(wrapRow);
			vStack.Controls.Add(new TextBlock("API key", 13f, Theme.Soft)
			{
				SingleLine = true
			});
			key = new InputBox("Pega tu API key de RunningHub", password: true);
			FlatBtn flatBtn2 = new FlatBtn(BtnKind.Secondary, "Pegar");
			flatBtn2.Click += delegate
			{
				accountPage.TakeClipboard(force: true);
			};
			eye = new FlatBtn(BtnKind.Square, "", "eye")
			{
				IconSize = 16f,
				Checkable = true
			};
			eye.Size = new Size(Theme.Px(36f), Theme.Px(36f));
			eye.CheckedChanged += delegate(FlatBtn b)
			{
				accountPage.key.Box.UseSystemPasswordChar = !b.Checked;
			};
			key.Height = Theme.Px(36f);
			vStack.Controls.Add(new HRow(key, flatBtn2, eye)
			{
				Grow = key,
				Gap = 6,
				BackColor = Theme.Bg
			});
			vStack.Controls.Add(new TextBlock("Workflow ID", 13f, Theme.Soft)
			{
				SingleLine = true
			});
			wf = new InputBox("ID o dirección …/workflow/2114…")
			{
				Height = Theme.Px(36f)
			};
			FlatBtn flatBtn3 = new FlatBtn(BtnKind.Secondary, "Pegar");
			flatBtn3.Click += delegate
			{
				try
				{
					accountPage.wf.Text = Refine.ParseWorkflowId(Clipboard.GetText());
				}
				catch (Exception)
				{
				}
			};
			vStack.Controls.Add(new HRow(wf, flatBtn3)
			{
				Grow = wf,
				Gap = 6,
				BackColor = Theme.Bg
			});
			vStack.Controls.Add(new TextBlock("Sube «Refine AI.ken Contextos API.json» a tu workspace, pulsa Guardar y córrelo una vez desde la web (con una imagen en los dos nodos de imagen). Luego copia la dirección de la página y pégala aquí."));
			FlatBtn flatBtn4 = new FlatBtn(BtnKind.Secondary, "Guardar el flujo (.json) en…");
			flatBtn4.Click += delegate
			{
				accountPage.ExportFlow();
			};
			if (!File.Exists(FlowPath()))
			{
				Flex.SetShown(flatBtn4, on: false);
			}
			vStack.Controls.Add(flatBtn4);
			vStack.Controls.Add(new TextBlock("Servidor", 13f, Theme.Soft)
			{
				SingleLine = true
			});
			server = new InputBox("https://www.runninghub.ai");
			vStack.Controls.Add(server);
			ok = new FlatBtn(BtnKind.Primary, "Verificar y guardar")
			{
				Height = Theme.Px(42f)
			};
			ok.Click += delegate
			{
				accountPage.Verify();
			};
			vStack.Controls.Add(ok);
			msg = new TextBlock("")
			{
				Dot = Theme.Red
			};
			vStack.Controls.Add(msg);
			FlatBtn flatBtn5 = new FlatBtn(BtnKind.Link, "Ver consumo");
			flatBtn5.Click += delegate
			{
				Util.Open((Refine.Str(accountPage.cfg, "billing_url").Length > 0) ? Refine.Str(accountPage.cfg, "billing_url") : Refine.Str(accountPage.cfg, "site_url"));
			};
			FlatBtn flatBtn6 = new FlatBtn(BtnKind.Link, "Ajustes avanzados…");
			flatBtn6.Click += delegate
			{
				panel.OpenSettings();
			};
			WrapRow wrapRow2 = new WrapRow
			{
				Gap = 18,
				BackColor = Theme.Bg
			};
			wrapRow2.Controls.Add(flatBtn5);
			wrapRow2.Controls.Add(flatBtn6);
			vStack.Controls.Add(wrapRow2);
			base.Controls.Add(new DarkScroll(vStack)
			{
				Dock = DockStyle.Fill,
				BackColor = Theme.Bg
			});
		}

		public static string FlowPath()
		{
			return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "", "flow", "Refine AI.ken Contextos API.json");
		}

		public void Load(Dictionary<string, object> c)
		{
			cfg = new Dictionary<string, object>(c);
			key.Text = "";
			key.Placeholder = ((Refine.Str(cfg, "api_key").Length > 0) ? "(ya tienes una clave guardada; pega otra para cambiarla)" : "Pega tu API key de RunningHub");
			wf.Text = Refine.Str(cfg, "workflow_id");
			server.Text = Refine.Str(cfg, "base_url");
			if (Refine.Str(cfg, "api_key").Length == 0)
			{
				SetMsg(Theme.Red, "Sin cuenta conectada");
			}
			else if (Refine.Str(cfg, "workflow_id").Length == 0 && Refine.Str(cfg, "app_id").Length == 0)
			{
				SetMsg(Theme.Amber, "Cuenta conectada · falta el Workflow ID de tu flujo");
			}
			else
			{
				SetMsg(Theme.Green, "Conectada · sirve en los tres programas");
			}
		}

		public void FocusStep(int step)
		{
			if (step == 4)
			{
				wf.Box.Focus();
			}
			else
			{
				key.Box.Focus();
			}
		}

		private void SetMsg(Color? dot, string text)
		{
			msg.Dot = dot;
			msg.Text = text;
			msg.Invalidate();
		}

		private void ExportFlow()
		{
			string text = FlowPath();
			using (SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Title = "Guardar flujo para RunningHub",
				FileName = Path.GetFileName(text),
				Filter = "Flujo de ComfyUI (*.json)|*.json",
				InitialDirectory = Refine.DocumentsDir
			})
			{
				if (saveFileDialog.ShowDialog(this) != DialogResult.OK)
				{
					return;
				}
				File.Copy(text, saveFileDialog.FileName, overwrite: true);
				string text2 = Path.Combine(Path.GetDirectoryName(text), "sin_foto.png");
				if (File.Exists(text2))
				{
					try
					{
						File.Copy(text2, Path.Combine(Path.GetDirectoryName(saveFileDialog.FileName), "sin_foto.png"), overwrite: true);
					}
					catch (Exception)
					{
					}
				}
				SetMsg(null, "Flujo guardado en: " + saveFileDialog.FileName);
			}
		}

		public void TakeClipboard(bool force)
		{
			string text;
			try
			{
				text = (Clipboard.GetText() ?? "").Trim();
			}
			catch (Exception)
			{
				return;
			}
			if (text.Length == 0 || text == key.Text.Trim())
			{
				if (force && text.Length == 0)
				{
					SetMsg(null, "No hay texto copiado.");
				}
			}
			else if (KeyRe.IsMatch(text))
			{
				key.Text = text;
				SetMsg(null, "API key pegada desde el portapapeles. Pulsa «Verificar y guardar».");
			}
			else if (force)
			{
				SetMsg(null, "Lo que hay en el portapapeles no parece una API key.");
			}
		}

		private async void Verify()
		{
			cfg = Refine.LoadConfig();
			string text = key.Text.Trim();
			if (text.Length > 0)
			{
				cfg["api_key"] = text;
			}
			cfg["workflow_id"] = Refine.ParseWorkflowId(wf.Text);
			if (server.Text.Trim().Length > 0)
			{
				cfg["base_url"] = server.Text.Trim();
			}
			if (Refine.Str(cfg, "api_key").Length == 0)
			{
				SetMsg(Theme.Red, "Pega primero tu API key.");
				return;
			}
			try
			{
				Refine.SaveConfig(cfg);
			}
			catch (Exception ex)
			{
				SetMsg(Theme.Red, "No se pudo guardar: " + ex.Message);
				return;
			}
			ok.Enabled = false;
			SetMsg(null, "Verificando…");
			RunningHubClient client = new RunningHubClient(Refine.Str(cfg, "api_key"), Refine.Str(cfg, "base_url"));
			try
			{
				double? num = Refine.ParseCredits(await client.AccountStatus());
				string text2 = "Cuenta conectada" + (num.HasValue ? (" · " + Refine.FmtCredits(num.Value) + " créditos") : "");
				Color color = Theme.Green;
				if (Refine.Str(cfg, "workflow_id").Length == 0)
				{
					text2 += ". Falta el Workflow ID de tu flujo.";
					color = Theme.Amber;
				}
				else
				{
					HashSet<string> ids = null;
					try
					{
						ids = await client.WorkflowNodeIds(Refine.Str(cfg, "workflow_id"));
					}
					catch (RHException)
					{
					}
					if (ids != null && ids.Count > 0 && (!ids.Contains(Refine.Str(cfg, "node_image")) || !ids.Contains(Refine.Str(cfg, "node_prompt"))))
					{
						text2 += ". Ese Workflow ID no parece el flujo de Refine AI.ken.";
						color = Theme.Amber;
					}
					else if (ids == null || ids.Count <= 0 || ids.Contains(Refine.Str(cfg, "node_site")))
					{
						text2 = ((ids == null || ids.Count <= 0) ? (text2 + ". Ya puedes generar.") : (text2 + " · flujo encontrado. Ya puedes generar."));
					}
					else
					{
						text2 += ". Ese flujo es una versión anterior (sin foto del lugar). Sube el flujo nuevo.";
						color = Theme.Amber;
					}
				}
				if (!base.IsDisposed)
				{
					SetMsg(color, text2);
				}
			}
			catch (RHException ex3)
			{
				if (!base.IsDisposed)
				{
					SetMsg(Theme.Amber, "Clave guardada, pero no se pudieron leer los créditos (" + ex3.Message + ").");
				}
			}
			if (!base.IsDisposed)
			{
				ok.Enabled = true;
				ok.Text = "Verificar de nuevo";
				key.Text = "";
			}
			if (this.Saved != null)
			{
				this.Saved();
			}
		}

		public void TestFill(string k, string w)
		{
			key.Text = k;
			wf.Text = w;
		}

		public void TestVerify()
		{
			Verify();
		}
	}
}
