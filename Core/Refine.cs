using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AIken.Refine
{
	public static class Refine
	{
		public const string Version = "0.9.19";

		// AI App pública de Refine AI.ken en RunningHub: el modo API la usa por defecto (cuenta para las recompensas de creador)
		public const string DefaultAppId = "2114488147722715138";

		// workflow público de Refine AI.ken: lo abre «Generar en la web» si el usuario no tiene su propio Workflow ID
		public const string DefaultWebWorkflowId = "2134806694889885698";

		public const string Channel = "BETA";

		public const string AppName = "Refine AI.ken";

		public static string Host = "Revit";

		public const int HistoryMax = 300;

		public const int SeedMax = 999999;

		public const long MaxUploadBytes = 9437184L;

		private static string configDir;

		public static readonly Dictionary<int, string> ErrorsEs = new Dictionary<int, string>
		{
			{ 810, "El flujo no está guardado o todavía no se corrió desde la web. Ábrelo en RunningHub, guárdalo y córrelo una vez con cualquier imagen; luego vuelve a generar." },
			{ 380, "No se encontró el flujo. Revisa el Workflow ID en Cuenta." },
			{ 821, "No te alcanzan los créditos pagados de RunningHub: con la API solo se gastan créditos comprados (los gratuitos no sirven). Recarga en RunningHub > tu perfil > Credits package > Top up, o usa «Generar en la web · créditos gratis»." },
			{ 416, "No te alcanzan los créditos de RunningHub. Recarga en RunningHub > tu perfil > Credits package > Top up y vuelve a generar." },
			{ 412, "La API key no es válida. Vuelve a conectarla en Cuenta." },
			{ 421, "Tu cola de RunningHub está llena (hay otra tarea en curso)." },
			{ 814, "Llegaste al límite de tareas en cola de tu plan de RunningHub." },
			{ 901, "La AI App de Refine AI.ken no está disponible ahora en RunningHub (puede estar en revisión). Vuelve a intentarlo más tarde, usa «Generar en la web · créditos gratis», o usa tu propio flujo: deja vacío el AI App ID en Cuenta > Ajustes avanzados." }
		};

		public static readonly int[] QueueFullCodes = new int[2] { 421, 814 };

		public static readonly Dictionary<int, string> StillWorkingCodes = new Dictionary<int, string>
		{
			{ 804, "RUNNING" },
			{ 813, "QUEUED" }
		};

		public static readonly Dictionary<string, string> StatusEs = new Dictionary<string, string>
		{
			{ "QUEUED", "En cola en RunningHub (esperando una máquina libre)…" },
			{ "RUNNING", "Generando en RunningHub…" },
			{ "SUCCESS", "Terminado" },
			{ "FAILED", "Falló en RunningHub" }
		};

		public static readonly string[][] Contexts = new string[7][]
		{
			new string[4] { "ninguno", "Ninguno", "same surroundings as reference", "same surroundings as reference" },
			new string[4] { "selva", "\ud83c\udf34 Selva", "Amazon rainforest surroundings, tall broadleaf trees and palms behind the building, dense green canopy, tropical plants and green lawn around it", "Amazon rainforest surroundings seen from above, dense green tree canopy around the site, green lawn and tropical plants next to the building" },
			new string[4] { "andino", "⛰ Andino", "semi-arid Andean landscape, dry golden grass, scattered eucalyptus trees, brown mountains in the distance", "semi-arid Andean terrain seen from above, dry golden grass and scattered eucalyptus trees around the site, brown mountains at the horizon" },
			new string[4] { "desierto", "\ud83c\udfdc Desierto", "coastal desert surroundings, golden sand dunes in the distance, sandy ground with a few dry shrubs and rocks around the building", "coastal desert terrain seen from above, sandy ground with wind ripples and a few dry shrubs around the site, dunes at the horizon" },
			new string[4] { "playa", "\ud83c\udfd6 Playa", "coastal beach surroundings, light sand, ocean in the distance, scattered palm trees, low coastal vegetation", "beachfront site seen from above, light sand, ocean along one side, scattered palm trees and low coastal vegetation" },
			new string[4] { "hielo", "❄ Hielo", "high Andean setting, snow-capped mountains in the distance, snow on the ground and roofs, clean facade, warm interior lights on", "high Andean terrain seen from above, snow on the ground and roofs around the site, snow-capped mountains at the horizon, warm interior lights on" },
			new string[4] { "urbano", "\ud83c\udfd8 Urbano", "upscale residential neighborhood, modern neighbor houses on both sides, trees and gardens, paved street with sidewalk in front", "upscale residential neighborhood seen from above, modern neighbor houses with flat and hipped roofs around the site, trees, gardens and paved streets, wooded hills in the distance" }
		};

		public static readonly string[][] Views = new string[3][]
		{
			new string[3] { "pie", "A pie", "eye-level view, same camera height and angle as reference, building unchanged" },
			new string[3] { "elevada", "Elevada", "elevated view, same camera height and angle as reference, building unchanged" },
			new string[3] { "dron", "Dron", "aerial drone view, same camera height and angle as reference, building and site layout unchanged" }
		};

		public const string SitePhotoPrompt = "place the building from image 1 into the setting of image 2, same terrain, vegetation and surroundings as image 2, building unchanged";

		public const string NoHourPrompt = "same lighting and sky as reference";

		public static readonly Moment[] Moments = new Moment[7]
		{
			new Moment(5, 7, "\ud83c\udf05", "Amanecer", "early sunrise, soft warm low sunlight, pale pink and light blue sky, gentle long shadows"),
			new Moment(8, 10, "\ud83c\udf24", "Mañana", "morning daylight, fresh bright sunlight, clear blue sky, crisp soft shadows"),
			new Moment(11, 13, "☀", "Mediodía", "midday, high overhead sun, bright neutral daylight, short sharp shadows, deep blue sky"),
			new Moment(14, 16, "\ud83c\udf24", "Tarde", "afternoon daylight, warm bright sunlight, blue sky with a few white clouds, medium soft shadows"),
			new Moment(17, 18, "\ud83c\udf07", "Atardecer", "golden hour sunset, warm low sunlight, long soft shadows, orange and pink sky, warm interior lights starting to glow"),
			new Moment(19, 19, "\ud83c\udf06", "Hora azul", "blue hour after sunset, deep blue twilight sky, warm interior lights on, soft facade lighting, street lamps on"),
			new Moment(20, 4, "\ud83c\udf19", "Noche", "night scene, dark night sky, warm interior lights on, soft facade and landscape lighting, street lamps glowing")
		};

		public const string CostUnitCredits = "credits";

		public static readonly string[] CreditKeys = new string[12]
		{
			"remainPoint", "remainPoints", "remainCredits", "remainCredit", "remain_credits", "credits", "creditBalance", "credit", "remainPoints", "points",
			"remainCoins", "remain_coins"
		};

		public const string CreditUnit = "créditos";

		private static string lastAccountKeys;

		public static string ConfigDir
		{
			get
			{
				if (configDir != null)
				{
					return configDir;
				}
				string text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (string.IsNullOrEmpty(text))
				{
					text = Environment.GetEnvironmentVariable("HOME") ?? ".";
				}
				return Path.Combine(text, ".refine_ai_ken");
			}
			set
			{
				configDir = value;
			}
		}

		public static string ConfigPath => Path.Combine(ConfigDir, "config.json");

		public static string HistoryPath => Path.Combine(ConfigDir, "history.json");

		public static string TmpDir
		{
			get
			{
				string text = Path.Combine(ConfigDir, "tmp");
				Directory.CreateDirectory(text);
				return text;
			}
		}

		public static string DocumentsDir
		{
			get
			{
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
				if (!string.IsNullOrEmpty(folderPath))
				{
					return folderPath;
				}
				return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			}
		}

		public static Dictionary<string, object> Defaults()
		{
			return new Dictionary<string, object>
			{
				{ "api_key", "" },
				{ "app_id", DefaultAppId },
				{ "web_workflow_id", DefaultWebWorkflowId },
				{ "workflow_id", "" },
				{ "flow_version", 3L },
				{ "base_url", "https://www.runninghub.ai" },
				{ "base_prompt", "High Definition HD, Increase Detail, 4k" },
				{ "node_image", "262" },
				{ "node_prompt", "236" },
				{ "node_scale", "238" },
				{ "node_save", "260" },
				{ "node_site", "296" },
				{ "node_seed", "263" },
				{ "node_seed_refine", "248" },
				{ "scale_1k", "1" },
				{ "scale_2k", "2" },
				{ "scale_4k", "4" },
				{ "res_scheme", 2L },
				{ "output_dir", "" },
				{ "poll_seconds", 5L },
				{ "timeout_minutes", 30L },
				{ "site_url", "https://www.runninghub.ai" },
				{ "api_key_url", "https://www.runninghub.ai/call-api/bill-task?tab=keys&type=consumer" },
				{ "billing_url", "https://www.runninghub.ai/call-api/bill-task" },
				{
					"cost_history",
					new Dictionary<string, object>
					{
						{
							"1K",
							new List<object>()
						},
						{
							"2K",
							new List<object>()
						},
						{
							"4K",
							new List<object>()
						}
					}
				},
				{
					"time_history",
					new Dictionary<string, object>
					{
						{
							"1K",
							new List<object> { 135L }
						},
						{
							"2K",
							new List<object>()
						},
						{
							"4K",
							new List<object>()
						}
					}
				}
			};
		}

		public static int MomentForHour(int hour)
		{
			int num = (hour % 24 + 24) % 24;
			if (num < 5 || num >= 20)
			{
				return 6;
			}
			int num2 = 0;
			if (num >= 8)
			{
				num2++;
			}
			if (num >= 11)
			{
				num2++;
			}
			if (num >= 14)
			{
				num2++;
			}
			if (num >= 17)
			{
				num2++;
			}
			if (num >= 19)
			{
				num2++;
			}
			return num2;
		}

		public static string ContextPrompt(string key, bool aerial = false)
		{
			string[][] contexts = Contexts;
			foreach (string[] array in contexts)
			{
				if (array[0] == key)
				{
					if (!aerial)
					{
						return array[2];
					}
					return array[3];
				}
			}
			return Contexts[0][2];
		}

		public static string ViewPrompt(string view)
		{
			string[][] views = Views;
			foreach (string[] array in views)
			{
				if (array[0] == view)
				{
					return array[2];
				}
			}
			return Views[0][2];
		}

		public static bool IsAerial(string view)
		{
			return view == "dron";
		}

		public static string BuildPrompt(params string[] items)
		{
			List<string> list = new List<string>();
			foreach (string text in items)
			{
				if (text != null)
				{
					string text2 = text.Trim().Trim(',').Trim();
					if (text2.Length > 0)
					{
						list.Add(text2);
					}
				}
			}
			return string.Join(", ", list.ToArray());
		}

		public static string ScenePrompt(string basePrompt, string context, bool sitePhoto, int? hour, string extra, string view = "pie", bool contextOn = true)
		{
			string text = ((!contextOn) ? null : (sitePhoto ? "place the building from image 1 into the setting of image 2, same terrain, vegetation and surroundings as image 2, building unchanged" : ContextPrompt(context ?? "ninguno", IsAerial(view))));
			string text2 = (hour.HasValue ? Moments[MomentForHour(hour.Value)].Prompt : (contextOn ? "same lighting and sky as reference" : null));
			return BuildPrompt(basePrompt, contextOn ? ViewPrompt(view ?? "pie") : null, text, text2, extra);
		}

		public static string DescribeFailure(Dictionary<string, object> reason, Dictionary<string, object> cfg)
		{
			reason = reason ?? new Dictionary<string, object>();
			string text = Str(reason, "exception_message").Trim();
			string text2 = Str(reason, "exception_type").Trim();
			string text3 = Str(reason, "node_name").Trim();
			string text4 = Str(reason, "node_id").Trim();
			if (text3.Length == 0)
			{
				text3 = Str(reason, "node_type").Trim();
			}
			string text5 = (text + " " + text2).ToLowerInvariant();
			string text6 = text.Split('\n')[0].Trim();
			if (text6.Length > 220)
			{
				text6 = text6.Substring(0, 217) + "…";
			}
			string text7 = "";
			if (text5.Contains("out of memory") || text5.Contains("outofmemory") || text5.Contains("allocation on device") || text5.Contains("vram"))
			{
				text7 = "La máquina de RunningHub se quedó sin memoria de video: pulsa Reintentar (suele salir a la segunda) o prueba en 1K o 2K.";
			}
			else if (text5.Contains("cannot identify image") || text5.Contains("invalid image") || text5.Contains("truncated"))
			{
				text7 = "No se pudo leer una de las imágenes subidas: vuelve a capturar o usa un PNG/JPG.";
			}
			else if (text5.Contains("no such file or directory"))
			{
				text7 = "El flujo guardado apunta a una imagen que no existe: ábrelo en RunningHub, sube una imagen en ese nodo, guárdalo y córrelo una vez.";
			}
			else if (text5.Contains("value not in list") || text5.Contains("required input is missing") || text5.Contains("failed validation"))
			{
				text7 = "Un nodo del flujo pide un modelo o archivo que no está disponible: ábrelo en RunningHub y córrelo una vez.";
			}
			else if (text4.Length > 0 && cfg != null && text4 == Str(cfg, "node_site"))
			{
				text7 = "Falló la parte de la foto del lugar del flujo.";
			}
			string text8 = ((text4.Length > 0 || text3.Length > 0) ? ("Falló el nodo " + text4 + ((text3.Length > 0) ? (" (" + text3 + ")") : "")) : "");
			string[] array = new string[2] { text8, text6 }.Where((string x) => x.Length > 0).ToArray();
			string text9 = ((array.Length == 0) ? "La tarea falló en RunningHub (no dio el motivo)." : string.Join(": ", array));
			if (!text9.EndsWith(".") && !text9.EndsWith("…"))
			{
				text9 += ".";
			}
			if (text7.Length <= 0)
			{
				return text9;
			}
			return text9 + " " + text7;
		}

		public static void LogEvent(string text)
		{
			try
			{
				Directory.CreateDirectory(ConfigDir);
				string text2 = Path.Combine(ConfigDir, "registro.txt");
				if (File.Exists(text2) && new FileInfo(text2).Length > 524288)
				{
					try
					{
						File.Delete(text2 + ".old");
					}
					catch (Exception)
					{
					}
					File.Move(text2, text2 + ".old");
				}
				File.AppendAllText(text2, "[" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss") + "] [" + Host + "] " + text + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch (Exception)
			{
			}
		}

		public static string ParseWorkflowId(string text)
		{
			string text2 = (text ?? "").Trim();
			Match match = Regex.Match(text2, "workflow/(\\d{8,})");
			if (!match.Success)
			{
				match = Regex.Match(text2, "(\\d{12,})");
			}
			if (!match.Success)
			{
				return text2;
			}
			return match.Groups[1].Value;
		}

		public static int? ParseInt(object v)
		{
			if (v == null)
			{
				return null;
			}
			if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return (int)result;
			}
			return null;
		}

		public static double? ParseCredits(Dictionary<string, object> d)
		{
			if (d == null)
			{
				return null;
			}
			string[] creditKeys = CreditKeys;
			foreach (string key in creditKeys)
			{
				if (d.TryGetValue(key, out var value) && value != null && !(value is Dictionary<string, object>) && !(value is List<object>) && double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					return result;
				}
			}
			return null;
		}

		public static string FmtCredits(double v)
		{
			double num = Math.Round(v, 2);
			if (!(Math.Abs(num - Math.Round(num)) < 0.005))
			{
				return num.ToString("0.##", CultureInfo.InvariantCulture);
			}
			return Math.Round(num).ToString("0", CultureInfo.InvariantCulture);
		}

		public static string CostText(Dictionary<string, object> r)
		{
			if (r == null || !r.ContainsKey("cost") || r["cost"] == null)
			{
				return null;
			}
			if (!double.TryParse(Str(r, "cost"), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return null;
			}
			return FmtCredits(result) + " " + ((Str(r, "cost_unit") == "credits") ? "créditos" : "RH coins");
		}

		public static void LogAccount(Dictionary<string, object> d)
		{
			if (d != null)
			{
				string text = string.Join(",", d.Keys.OrderBy((string k) => k).ToArray());
				if (!(text == lastAccountKeys))
				{
					lastAccountKeys = text;
					LogEvent("accountStatus: " + MiniJson.Serialize(d));
				}
			}
		}

		public static string FmtSecs(double secs)
		{
			int num = Math.Max(0, (int)secs);
			return $"{num / 60}:{num % 60:00}";
		}

		public static string Str(Dictionary<string, object> cfg, string key)
		{
			if (cfg != null && cfg.TryGetValue(key, out var value) && value != null)
			{
				return Convert.ToString(value, CultureInfo.InvariantCulture);
			}
			if (!Defaults().TryGetValue(key, out var value2) || value2 == null)
			{
				return "";
			}
			return Convert.ToString(value2, CultureInfo.InvariantCulture);
		}

		public static int IntOf(Dictionary<string, object> cfg, string key, int def)
		{
			if (cfg != null && cfg.TryGetValue(key, out var value))
			{
				int? num = ParseInt(value);
				if (num.HasValue)
				{
					return num.Value;
				}
			}
			return def;
		}

		private static Dictionary<string, object> ReadJsonObject(string path)
		{
			try
			{
				if (!File.Exists(path))
				{
					return null;
				}
				return MiniJson.ParseObject(File.ReadAllText(path, Encoding.UTF8));
			}
			catch (Exception)
			{
				return null;
			}
		}

		public static Dictionary<string, object> LoadConfig()
		{
			Dictionary<string, object> dictionary = ReadJsonObject(ConfigPath);
			Dictionary<string, object> dictionary2 = Defaults();
			if (dictionary != null)
			{
				foreach (KeyValuePair<string, object> item in dictionary)
				{
					dictionary2[item.Key] = item.Value;
				}
			}
			if (dictionary != null && ParseInt(dictionary.ContainsKey("flow_version") ? dictionary["flow_version"] : null) != 3)
			{
				string text = (dictionary.ContainsKey("app_id") ? Convert.ToString(dictionary["app_id"]) : "");
				string text2 = (dictionary.ContainsKey("workflow_id") ? Convert.ToString(dictionary["workflow_id"]) : "");
				if (!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(text2))
				{
					dictionary2["old_ids"] = new Dictionary<string, object>
					{
						{
							"app_id",
							text ?? ""
						},
						{
							"workflow_id",
							text2 ?? ""
						}
					};
				}
				dictionary2["app_id"] = "";
				dictionary2["workflow_id"] = "";
				dictionary2["node_site"] = "296";
				dictionary2["flow_version"] = 3L;
			}
			dictionary2["workflow_id"] = ParseWorkflowId(Str(dictionary2, "workflow_id"));
			// una sola vez al actualizar: se pone la AI App de Refine AI.ken aunque hubiera otro ID guardado de versiones
			// anteriores; si luego el usuario la cambia o la borra en Ajustes avanzados, se respeta
			if (Str(dictionary2, "app_default") != DefaultAppId)
			{
				dictionary2["app_id"] = DefaultAppId;
				dictionary2["app_default"] = DefaultAppId;
			}
			// un Workflow ID pegado en el campo de la AI App no es una app
			string wfId = Str(dictionary2, "workflow_id").Trim();
			if (wfId.Length > 0 && Str(dictionary2, "app_id").Trim() == wfId)
			{
				dictionary2["app_id"] = DefaultAppId;
			}
			if (!(dictionary2["cost_history"] is Dictionary<string, object>))
			{
				dictionary2["cost_history"] = Defaults()["cost_history"];
			}
			if (!(dictionary2["time_history"] is Dictionary<string, object>))
			{
				dictionary2["time_history"] = Defaults()["time_history"];
			}
			if (Str(dictionary2, "cost_unit") != "credits")
			{
				dictionary2["cost_history"] = Defaults()["cost_history"];
				dictionary2["cost_unit"] = "credits";
			}
			return dictionary2;
		}

		public static void SaveConfig(Dictionary<string, object> cfg)
		{
			Directory.CreateDirectory(ConfigDir);
			Dictionary<string, object> dictionary = ReadJsonObject(ConfigPath) ?? new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> item in cfg)
			{
				dictionary[item.Key] = item.Value;
			}
			string text = ConfigPath + ".tmp";
			File.WriteAllText(text, MiniJson.Serialize(dictionary, pretty: true), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			if (File.Exists(ConfigPath))
			{
				File.Delete(ConfigPath);
			}
			File.Move(text, ConfigPath);
		}

		private static List<double> Measures(Dictionary<string, object> cfg, string key, string tag)
		{
			List<double> list = new List<double>();
			if (cfg.TryGetValue(key, out var value) && value is Dictionary<string, object> && ((Dictionary<string, object>)value).TryGetValue(tag, out var value2) && value2 is List<object>)
			{
				foreach (object item in (List<object>)value2)
				{
					if (item != null && double.TryParse(Convert.ToString(item, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.0)
					{
						list.Add(result);
					}
				}
			}
			return list;
		}

		public static double? AvgCost(Dictionary<string, object> cfg, string tag)
		{
			List<double> list = Measures(cfg, "cost_history", tag);
			if (list.Count <= 0)
			{
				return null;
			}
			return list.Average();
		}

		public static double? AvgTime(Dictionary<string, object> cfg, string tag)
		{
			List<double> list = Measures(cfg, "time_history", tag);
			if (list.Count <= 0)
			{
				return null;
			}
			return list.Average();
		}

		public static void PushMeasure(Dictionary<string, object> cfg, string key, string tag, double value)
		{
			if (!cfg.TryGetValue(key, out var value2) || !(value2 is Dictionary<string, object>))
			{
				value2 = (cfg[key] = new Dictionary<string, object>());
			}
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value2;
			if (!dictionary2.TryGetValue(tag, out var value3) || !(value3 is List<object>))
			{
				value3 = (dictionary2[tag] = new List<object>());
			}
			List<object> list2 = (List<object>)value3;
			if (Math.Abs(value - Math.Round(value)) < 0.005)
			{
				list2.Add((long)Math.Round(value));
			}
			else
			{
				list2.Add(Math.Round(value, 2));
			}
			while (list2.Count > 5)
			{
				list2.RemoveAt(0);
			}
		}

		public static List<Dictionary<string, object>> LoadHistory()
		{
			try
			{
				if (!File.Exists(HistoryPath))
				{
					return new List<Dictionary<string, object>>();
				}
				return (!(MiniJson.Parse(File.ReadAllText(HistoryPath, Encoding.UTF8)) is List<object> source)) ? new List<Dictionary<string, object>>() : source.OfType<Dictionary<string, object>>().ToList();
			}
			catch (Exception)
			{
				return new List<Dictionary<string, object>>();
			}
		}

		public static void SaveHistory(List<Dictionary<string, object>> items)
		{
			try
			{
				Directory.CreateDirectory(ConfigDir);
				File.WriteAllText(HistoryPath, MiniJson.Serialize(items.Take(300).Cast<object>().ToList(), pretty: true), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch (Exception)
			{
			}
		}

		public static void AddHistory(Dictionary<string, object> rec)
		{
			List<Dictionary<string, object>> list = (from r in LoadHistory()
				where Str(r, "result") != Str(rec, "result")
				select r).ToList();
			list.Insert(0, rec);
			SaveHistory(list);
		}

		public static void UpdateHistory(string result, string key, object value)
		{
			List<Dictionary<string, object>> list = LoadHistory();
			Dictionary<string, object> dictionary = list.FirstOrDefault((Dictionary<string, object> x) => Str(x, "result") == result);
			if (dictionary != null)
			{
				dictionary[key] = value;
				SaveHistory(list);
			}
		}

		public static void RemoveHistory(string result)
		{
			SaveHistory((from r in LoadHistory()
				where Str(r, "result") != result
				select r).ToList());
		}
	}
}
