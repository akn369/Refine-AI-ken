using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace AIken.Refine
{
	public static class WebFlow
	{
		public const string PreviewTitle = "SIN MARCA · clic derecho > Guardar imagen";

		public static string TemplateOverride;

		public const string WebTemplateName = "Refine AI.ken Web.json";

		public static string WebTemplate(string apiTemplate)
		{
			string text = Path.Combine(Path.GetDirectoryName(apiTemplate) ?? "", "Refine AI.ken Web.json");
			if (!File.Exists(text))
			{
				return apiTemplate;
			}
			return text;
		}

		private static void SyncNamed(Dictionary<string, object> n)
		{
			if (!n.TryGetValue("widgets_values_named", out var value))
			{
				return;
			}
			Dictionary<string, object> dictionary = value as Dictionary<string, object>;
			List<object> list = Widgets(n);
			if (dictionary != null && list != null && dictionary.Count == list.Count)
			{
				List<string> list2 = dictionary.Keys.ToList();
				for (int i = 0; i < list2.Count; i++)
				{
					dictionary[list2[i]] = list[i];
				}
			}
		}

		private static Dictionary<string, object> FindNode(List<object> nodes, string id)
		{
			return nodes.OfType<Dictionary<string, object>>().FirstOrDefault((Dictionary<string, object> n) => Convert.ToString(n.ContainsKey("id") ? n["id"] : null, CultureInfo.InvariantCulture) == id);
		}

		private static List<object> Widgets(Dictionary<string, object> n)
		{
			if (n == null || !n.TryGetValue("widgets_values", out var value))
			{
				return null;
			}
			return value as List<object>;
		}

		private static void SetSeed(Dictionary<string, object> n, int seed)
		{
			List<object> list = Widgets(n);
			if (list == null)
			{
				return;
			}
			int num = ((Convert.ToString(n["type"]) == "KSamplerAdvanced") ? 1 : 0);
			if (list.Count > num)
			{
				list[num] = (long)seed;
				if (list.Count > num + 1 && list[num + 1] is string && new string[4] { "fixed", "randomize", "increment", "decrement" }.Contains((string)list[num + 1]))
				{
					list[num + 1] = "fixed";
				}
			}
		}

		private static long ToLong(object o)
		{
			if (!double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return 0L;
			}
			return (long)result;
		}

		public static Dictionary<string, object> Build(string template, Dictionary<string, object> cfg, string prompt, string scale, int seed, string image, string site)
		{
			if (!(MiniJson.Parse(File.ReadAllText(template, Encoding.UTF8)) is Dictionary<string, object> dictionary) || !dictionary.ContainsKey("nodes") || !(dictionary["nodes"] is List<object>))
			{
				throw new RHException("El flujo de Refine AI.ken está dañado: reinstala el plugin.");
			}
			List<object> list = (List<object>)dictionary["nodes"];
			Dictionary<string, object> n = FindNode(list, Refine.Str(cfg, "node_prompt"));
			if (Widgets(n) != null && Widgets(n).Count > 0)
			{
				Widgets(n)[0] = prompt;
			}
			Dictionary<string, object> n2 = FindNode(list, Refine.Str(cfg, "node_scale"));
			if (Widgets(n2) != null && Widgets(n2).Count > 0 && double.TryParse(scale, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				Widgets(n2)[0] = ((Math.Abs(result - Math.Round(result)) < 1E-09) ? ((object)(long)Math.Round(result)) : ((object)result));
			}
			SetSeed(FindNode(list, Refine.Str(cfg, "node_seed")), seed);
			SetSeed(FindNode(list, Refine.Str(cfg, "node_seed_refine")), seed);
			Dictionary<string, object> n3 = FindNode(list, Refine.Str(cfg, "node_image"));
			if (image != null && Widgets(n3) != null && Widgets(n3).Count > 0)
			{
				Widgets(n3)[0] = image;
			}
			Dictionary<string, object> n4 = FindNode(list, Refine.Str(cfg, "node_site"));
			if (site != null && Widgets(n4) != null && Widgets(n4).Count > 0)
			{
				Widgets(n4)[0] = site;
			}
			AddPreview(dictionary, list, FindNode(list, Refine.Str(cfg, "node_save")));
			foreach (Dictionary<string, object> item in list.OfType<Dictionary<string, object>>())
			{
				SyncNamed(item);
			}
			return dictionary;
		}

		private static void AddPreview(Dictionary<string, object> flow, List<object> nodes, Dictionary<string, object> save)
		{
			if (save == null || !flow.ContainsKey("links") || !(flow["links"] is List<object>) || nodes.OfType<Dictionary<string, object>>().Any((Dictionary<string, object> n) => Convert.ToString(n.ContainsKey("title") ? n["title"] : null).Contains("SIN MARCA")))
			{
				return;
			}
			List<object> list = (List<object>)flow["links"];
			Dictionary<string, object> dictionary = (save.ContainsKey("inputs") ? (save["inputs"] as List<object>) : null)?.OfType<Dictionary<string, object>>().FirstOrDefault((Dictionary<string, object> i) => Convert.ToString(i.ContainsKey("type") ? i["type"] : null) == "IMAGE" || Convert.ToString(i.ContainsKey("name") ? i["name"] : null) == "images");
			if (dictionary == null || !dictionary.ContainsKey("link") || dictionary["link"] == null)
			{
				return;
			}
			long inLink = ToLong(dictionary["link"]);
			List<object> list2 = list.OfType<List<object>>().FirstOrDefault((List<object> l) => l.Count >= 6 && ToLong(l[0]) == inLink);
			if (list2 == null)
			{
				return;
			}
			long num = ToLong(list2[1]);
			long num2 = ToLong(list2[2]);
			long num3 = Math.Max(ToLong(flow.ContainsKey("last_node_id") ? flow["last_node_id"] : ((object)0)), (from n in nodes.OfType<Dictionary<string, object>>()
				select ToLong(n["id"])).DefaultIfEmpty(0L).Max()) + 1;
			long num4 = Math.Max(ToLong(flow.ContainsKey("last_link_id") ? flow["last_link_id"] : ((object)0)), (from l in list.OfType<List<object>>()
				select ToLong(l[0])).DefaultIfEmpty(0L).Max()) + 1;
			double num5 = 0.0;
			double num6 = 0.0;
			double num7 = 420.0;
			double num8 = 520.0;
			List<object> list3 = (save.ContainsKey("pos") ? (save["pos"] as List<object>) : null);
			if (list3 != null && list3.Count >= 2)
			{
				num5 = ToDouble(list3[0]);
				num6 = ToDouble(list3[1]);
			}
			List<object> list4 = (save.ContainsKey("size") ? (save["size"] as List<object>) : null);
			if (list4 != null && list4.Count >= 2)
			{
				num7 = Math.Max(300.0, ToDouble(list4[0]));
				num8 = Math.Max(300.0, ToDouble(list4[1]));
			}
			Dictionary<string, object> item = new Dictionary<string, object>
			{
				{ "id", num3 },
				{ "type", "PreviewImage" },
				{
					"pos",
					new List<object>
					{
						num5 + num7 + 40.0,
						num6
					}
				},
				{
					"size",
					new List<object> { num7, num8 }
				},
				{
					"flags",
					new Dictionary<string, object>()
				},
				{
					"order",
					ToLong(save.ContainsKey("order") ? save["order"] : ((object)0)) + 1
				},
				{ "mode", 0L },
				{
					"inputs",
					new List<object>
					{
						new Dictionary<string, object>
						{
							{ "label", "images" },
							{ "name", "images" },
							{ "type", "IMAGE" },
							{ "link", num4 }
						}
					}
				},
				{
					"outputs",
					new List<object>
					{
						new Dictionary<string, object>
						{
							{ "label", "image_urls" },
							{ "name", "image_urls" },
							{ "type", "STRING" },
							{ "links", null }
						},
						new Dictionary<string, object>
						{
							{ "label", "images" },
							{ "name", "images" },
							{ "type", "IMAGE" },
							{ "links", null }
						}
					}
				},
				{ "title", "SIN MARCA · clic derecho > Guardar imagen" },
				{
					"properties",
					new Dictionary<string, object>
					{
						{ "Node name for S&R", "PreviewImage" },
						{
							"widget_ue_connectable",
							new Dictionary<string, object>()
						}
					}
				},
				{
					"widgets_values",
					new List<object>()
				},
				{
					"widgets_values_named",
					new Dictionary<string, object>()
				},
				{ "color", "#C2410C" },
				{ "bgcolor", "#3B2218" }
			};
			nodes.Add(item);
			list.Add(new List<object> { num4, num, num2, num3, 0L, "IMAGE" });
			Dictionary<string, object> dictionary2 = FindNode(nodes, num.ToString(CultureInfo.InvariantCulture));
			List<object> list5 = ((dictionary2 != null && dictionary2.ContainsKey("outputs")) ? (dictionary2["outputs"] as List<object>) : null);
			if (list5 != null && num2 < list5.Count && list5[(int)num2] is Dictionary<string, object> dictionary3)
			{
				List<object> list6 = (dictionary3.ContainsKey("links") ? (dictionary3["links"] as List<object>) : null);
				if (list6 == null)
				{
					list6 = (List<object>)(dictionary3["links"] = new List<object>());
				}
				list6.Add(num4);
			}
			flow["last_node_id"] = num3;
			flow["last_link_id"] = num4;
		}

		private static void SkipCaptioner(Dictionary<string, object> flow, List<object> nodes, string prompt)
		{
			List<object> list = (flow.ContainsKey("links") ? (flow["links"] as List<object>) : null);
			if (list == null)
			{
				return;
			}
			foreach (Dictionary<string, object> item in (from n in nodes.OfType<Dictionary<string, object>>()
				where Convert.ToString(n["type"]).IndexOf("Captioner", StringComparison.OrdinalIgnoreCase) >= 0
				select n).ToList())
			{
				item["mode"] = 2L;
				List<object> list2 = (item.ContainsKey("outputs") ? (item["outputs"] as List<object>) : null);
				if (list2 == null)
				{
					continue;
				}
				foreach (Dictionary<string, object> item2 in list2.OfType<Dictionary<string, object>>())
				{
					List<object> list3 = (item2.ContainsKey("links") ? (item2["links"] as List<object>) : null);
					if (list3 == null)
					{
						continue;
					}
					foreach (object item3 in list3.ToList())
					{
						long id = ToLong(item3);
						List<object> list4 = list.OfType<List<object>>().FirstOrDefault((List<object> x) => x.Count >= 6 && ToLong(x[0]) == id);
						if (list4 == null)
						{
							continue;
						}
						list.Remove(list4);
						Dictionary<string, object> dictionary = FindNode(nodes, ToLong(list4[3]).ToString(CultureInfo.InvariantCulture));
						if (dictionary == null)
						{
							continue;
						}
						List<object> list5 = (dictionary.ContainsKey("inputs") ? (dictionary["inputs"] as List<object>) : null);
						Dictionary<string, object> dictionary2 = list5?.OfType<Dictionary<string, object>>().FirstOrDefault((Dictionary<string, object> i) => i.ContainsKey("link") && i["link"] != null && ToLong(i["link"]) == id);
						List<object> list6 = Widgets(dictionary);
						if (dictionary2 != null && dictionary2.ContainsKey("widget") && list6 != null && list6.Count > 0)
						{
							if (list5.IndexOf(dictionary2) == list5.Count - 1)
							{
								list5.Remove(dictionary2);
							}
							else
							{
								dictionary2["link"] = null;
							}
							list6[0] = prompt;
						}
						else if (dictionary2 != null)
						{
							dictionary2["link"] = null;
							dictionary["mode"] = 2L;
						}
					}
					list3.Clear();
				}
			}
		}

		private static double ToDouble(object o)
		{
			if (!double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return 0.0;
			}
			return result;
		}

		public static void Save(Dictionary<string, object> flow, string path)
		{
			File.WriteAllText(path, MiniJson.Serialize(flow), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
	}
}
