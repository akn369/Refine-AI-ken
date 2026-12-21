using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class HistoryPage : Panel
	{
		private readonly PanelForm panel;

		private readonly HistoryList list = new HistoryList();

		private readonly TextBlock count;

		private readonly FlatBtn bSeed;

		private readonly FlatBtn bBase;

		private readonly FlatBtn bDel;

		private List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();

		private Dictionary<string, object> current;

		private static readonly Dictionary<string, string> CtxNames = new Dictionary<string, string>
		{
			{ "ninguno", "Ninguno" },
			{ "selva", "Selva" },
			{ "andino", "Andino" },
			{ "desierto", "Desierto" },
			{ "playa", "Playa" },
			{ "hielo", "Hielo" },
			{ "urbano", "Urbano" },
			{ "foto", "Foto del lugar" }
		};

		public int Count => items.Count;

		public string Info
		{
			get
			{
				if (current != null)
				{
					return Title(current) + " · " + Meta(current);
				}
				return "";
			}
		}

		public HistoryPage(PanelForm panel)
		{
			HistoryPage historyPage = this;
			this.panel = panel;
			BackColor = Theme.Bg;
			base.Padding = new Padding(Theme.Px(14f), Theme.Px(14f), Theme.Px(8f), Theme.Px(12f));
			VStack vStack = new VStack
			{
				Gap = 4,
				Dock = DockStyle.Top,
				BackColor = Theme.Bg
			};
			vStack.Controls.Add(new TextBlock("Historial", 15f, Theme.Text, head: true));
			count = new TextBlock("");
			vStack.Controls.Add(count);
			vStack.Height = Theme.Px(52f);
			HRow hRow = new HRow
			{
				Dock = DockStyle.Bottom,
				Gap = 6,
				BackColor = Theme.Bg,
				Height = Theme.Px(40f)
			};
			bSeed = new FlatBtn(BtnKind.Ghost, "Usar variación");
			bBase = new FlatBtn(BtnKind.Ghost, "Reusar base");
			bDel = new FlatBtn(BtnKind.Ghost, "Quitar");
			bSeed.Click += delegate
			{
				if (historyPage.current != null)
				{
					panel.KeepSeed(Refine.ParseInt(historyPage.current.ContainsKey("seed") ? historyPage.current["seed"] : null));
				}
			};
			bBase.Click += delegate
			{
				if (historyPage.current != null && File.Exists(Refine.Str(historyPage.current, "base")))
				{
					panel.UseBaseImage(Refine.Str(historyPage.current, "base"));
				}
			};
			bDel.Click += delegate
			{
				if (historyPage.current != null)
				{
					Refine.RemoveHistory(Refine.Str(historyPage.current, "result"));
					historyPage.Reload();
				}
			};
			hRow.Controls.AddRange(new Control[3] { bSeed, bBase, bDel });
			hRow.MinHeight = Theme.Px(40f);
			list.Dock = DockStyle.Fill;
			list.SelectedChanged += delegate(int i)
			{
				historyPage.Select(i);
			};
			base.Controls.Add(list);
			base.Controls.Add(hRow);
			base.Controls.Add(vStack);
		}

		public static string Title(Dictionary<string, object> r)
		{
			List<string> list = new List<string> { Refine.Str(r, "res") + ((Refine.Str(r, "seed").Length > 0) ? (" · v" + Refine.Str(r, "seed")) : ((Refine.Str(r, "via") == "web") ? " · web" : "")) };
			string text = Refine.Str(r, "context");
			if (text.Length > 0 && text != "ninguno")
			{
				list.Add(CtxNames.ContainsKey(text) ? CtxNames[text] : text);
			}
			int? num = Refine.ParseInt(r.ContainsKey("hour") ? r["hour"] : null);
			if (num.HasValue)
			{
				list.Add($"{num.Value:00}:00");
			}
			return string.Join(" · ", list.ToArray());
		}

		public static string Meta(Dictionary<string, object> r)
		{
			string text = Refine.Str(r, "time");
			if (DateTime.TryParse(text, out var result))
			{
				string[] array = new string[12]
				{
					"ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct",
					"nov", "dic"
				};
				text = $"{result.Day} {array[result.Month - 1]} {result:HH:mm}";
			}
			List<string> list = new List<string>
			{
				text,
				(Refine.Str(r, "app").Length > 0) ? Refine.Str(r, "app") : "3ds Max"
			};
			string text2 = Refine.CostText(r);
			if (text2 != null)
			{
				list.Add(text2);
			}
			if (Refine.Str(r, "via") == "web")
			{
				list.Add("web · créditos gratis");
			}
			return string.Join(" · ", list.Where((string x) => x.Length > 0).ToArray());
		}

		public void Reload()
		{
			items = (from r in Refine.LoadHistory()
				where File.Exists(Refine.Str(r, "result"))
				select r).Take(150).ToList();
			list.SetItems(items.Select((Dictionary<string, object> r) => new HistoryList.Item
			{
				Rec = r,
				Title = Title(r),
				Meta = Meta(r),
				Thumb = Util.Cover(Refine.Str(r, "result"), Theme.Px(96f), Theme.Px(60f), Theme.Pf(6f))
			}));
			count.Text = ((items.Count > 0) ? (items.Count + " generaciones · compartido entre 3ds Max, SketchUp, Revit y Archicad") : "Todavía no hay generaciones.");
			if (items.Count > 0)
			{
				list.Selected = 0;
			}
			else
			{
				Select(-1);
			}
		}

		private void Select(int i)
		{
			current = ((i >= 0 && i < items.Count) ? items[i] : null);
			FlatBtn[] array = new FlatBtn[3] { bSeed, bBase, bDel };
			for (int j = 0; j < array.Length; j++)
			{
				array[j].Enabled = current != null;
			}
			if (current != null)
			{
				panel.ShowRecord(current);
			}
		}

		public void TestSelect(int i)
		{
			list.Selected = i;
		}

		public void TestUseSeed()
		{
			if (current != null)
			{
				panel.KeepSeed(Refine.ParseInt(current.ContainsKey("seed") ? current["seed"] : null));
			}
		}
	}
}
