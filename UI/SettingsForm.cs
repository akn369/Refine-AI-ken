using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class SettingsForm : Form
	{
		private readonly Dictionary<string, object> cfg;

		private readonly Dictionary<string, TextBox> fields = new Dictionary<string, TextBox>();

		public Dictionary<string, object> Result { get; private set; }

		public SettingsForm(Dictionary<string, object> cfg)
		{
			this.cfg = new Dictionary<string, object>(cfg);
			Text = "Ajustes avanzados · Refine AI.ken";
			Font = Theme.Body();
			BackColor = Theme.Bg;
			ForeColor = Theme.Text;
			base.FormBorderStyle = FormBorderStyle.FixedDialog;
			base.MaximizeBox = (base.MinimizeBox = false);
			base.StartPosition = FormStartPosition.CenterParent;
			base.ShowInTaskbar = false;
			base.AutoScaleMode = AutoScaleMode.None;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 2,
				AutoSize = true,
				Padding = new Padding(Theme.Px(16f))
			};
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			Add(tableLayoutPanel, "base_prompt", "Prompt base", multi: true);
			Add(tableLayoutPanel, "output_dir", "Carpeta de salida");
			Add(tableLayoutPanel, "capture_long_side", "Captura (px lado mayor)");
			Add(tableLayoutPanel, "base_url", "Servidor");
			Add(tableLayoutPanel, "app_id", "AI App ID (opcional)");
			Lbl lbl = new Lbl("IDs de nodos del flujo (solo si cambias el flujo)", 13f, Theme.Muted)
			{
				Margin = new Padding(0, Theme.Px(12f), 0, Theme.Px(4f))
			};
			tableLayoutPanel.Controls.Add(lbl);
			tableLayoutPanel.SetColumnSpan(lbl, 2);
			string[] array = new string[10] { "node_image|Imagen", "node_prompt|Prompt", "node_scale|Escala", "node_save|Guardar", "node_site|Foto del lugar", "node_seed|Semilla Klein", "node_seed_refine|Semilla Z-Image", "scale_1k|Valor 1K", "scale_2k|Valor 2K", "scale_4k|Valor 4K" };
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Split('|');
				Add(tableLayoutPanel, array2[0], array2[1]);
			}
			FlatBtn flatBtn = new FlatBtn(BtnKind.Primary, "Guardar")
			{
				Height = Theme.Px(38f),
				Width = Theme.Px(120f),
				Margin = new Padding(Theme.Px(6f))
			};
			flatBtn.Click += delegate
			{
				Collect();
				base.DialogResult = DialogResult.OK;
				Close();
			};
			FlatBtn flatBtn2 = new FlatBtn(BtnKind.Secondary, "Cancelar")
			{
				Margin = new Padding(Theme.Px(6f))
			};
			flatBtn2.Click += delegate
			{
				Close();
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
			{
				AutoSize = true,
				FlowDirection = FlowDirection.RightToLeft,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, Theme.Px(10f), 0, 0)
			};
			flowLayoutPanel.Controls.Add(flatBtn2);
			flowLayoutPanel.Controls.Add(flatBtn);
			tableLayoutPanel.Controls.Add(flowLayoutPanel);
			tableLayoutPanel.SetColumnSpan(flowLayoutPanel, 2);
			base.Controls.Add(tableLayoutPanel);
			AutoSize = true;
			base.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			base.ClientSize = new Size(Theme.Px(540f), 10);
		}

		private void Add(TableLayoutPanel t, string key, string label, bool multi = false)
		{
			string text = ((key == "capture_long_side") ? Refine.IntOf(cfg, key, 2048).ToString() : Refine.Str(cfg, key));
			TextBox value = new TextBox
			{
				Text = text,
				Dock = DockStyle.Fill,
				Multiline = multi,
				Height = (multi ? Theme.Px(48f) : Theme.Px(24f)),
				Width = Theme.Px(330f),
				BackColor = Theme.Surf,
				ForeColor = Theme.Text,
				BorderStyle = BorderStyle.FixedSingle,
				Margin = new Padding(Theme.Px(4f))
			};
			t.Controls.Add(new Lbl(label, 13f, Theme.Soft)
			{
				Margin = new Padding(0, Theme.Px(7f), Theme.Px(8f), 0)
			});
			t.Controls.Add(value);
			fields[key] = value;
		}

		private void Collect()
		{
			foreach (KeyValuePair<string, TextBox> field in fields)
			{
				string text = field.Value.Text.Trim();
				if (field.Key == "capture_long_side")
				{
					cfg[field.Key] = (long)Math.Max(512, Math.Min(8000, int.TryParse(text, out var result) ? result : 2048));
				}
				else
				{
					cfg[field.Key] = text;
				}
			}
			if (Refine.Str(cfg, "base_prompt").Trim().Length == 0)
			{
				cfg["base_prompt"] = Refine.Defaults()["base_prompt"];
			}
			if (Refine.Str(cfg, "base_url").Trim().Length == 0)
			{
				cfg["base_url"] = Refine.Defaults()["base_url"];
			}
			Result = cfg;
		}
	}
}
