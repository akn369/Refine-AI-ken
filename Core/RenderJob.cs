using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AIken.Refine
{
	public class RenderJob
	{
		private readonly Dictionary<string, object> cfg;

		private readonly string image;

		private readonly string prompt;

		private readonly string scale;

		private readonly string dest;

		private readonly string sitePath;

		private readonly bool siteReal;

		private readonly IJobListener listener;

		private readonly RunningHubClient client;

		private readonly CancellationTokenSource cts = new CancellationTokenSource();

		public Func<double, CancellationToken, Task> Delay = (double s, CancellationToken ct) => Task.Delay(TimeSpan.FromSeconds(s), ct);

		public int Seed { get; private set; }

		public string TaskId { get; private set; }

		public double QueueSecs { get; private set; }

		public double RunSecs { get; private set; }

		public double? CoinsBefore { get; private set; }

		public string Note { get; private set; }

		public Dictionary<string, object> Failure { get; private set; }

		public List<string> SentNodes { get; private set; }

		public bool Cancelled => cts.IsCancellationRequested;

		public RenderJob(Dictionary<string, object> cfg, string image, string prompt, string scale, string dest, int seed, string sitePath, bool siteReal, IJobListener listener)
		{
			this.cfg = cfg;
			this.image = image;
			this.prompt = prompt;
			this.scale = scale;
			this.dest = dest;
			this.sitePath = sitePath;
			this.siteReal = siteReal;
			this.listener = listener;
			Seed = seed;
			Note = "";
			client = new RunningHubClient(Refine.Str(cfg, "api_key"), Refine.Str(cfg, "base_url"));
		}

		public void Cancel()
		{
			if (!cts.IsCancellationRequested)
			{
				cts.Cancel();
				if (TaskId != null)
				{
					client.CancelTask(TaskId);
				}
			}
		}

		private void Progress(string t)
		{
			if (!Cancelled)
			{
				listener.OnProgress(t);
			}
		}

		private static Dictionary<string, object> Node(string id, string field, string value)
		{
			return new Dictionary<string, object>
			{
				{ "nodeId", id },
				{ "fieldName", field },
				{ "fieldValue", value }
			};
		}

		public async Task<string> RunAsync()
		{
			CancellationToken ct = cts.Token;
			try
			{
				CoinsBefore = Refine.ParseCredits(await client.AccountStatus(ct).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (RHException)
			{
				CoinsBefore = null;
			}
			ct.ThrowIfCancellationRequested();
			Progress("Subiendo imagen…");
			string fileName = await client.UploadImage(image, ct).ConfigureAwait(continueOnCapturedContext: false);
			// con AI App configurada se usa la app; si se dejó vacía, el flujo propio por Workflow ID
			string appId = Refine.Str(cfg, "app_id").Trim();
			string siteNode = Refine.Str(cfg, "node_site");
			string text = null;
			if (!string.IsNullOrEmpty(sitePath) && siteNode.Length > 0)
			{
				Progress("Subiendo foto del lugar…");
				text = await client.UploadImage(sitePath, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			ct.ThrowIfCancellationRequested();
			Progress("Enviando al flujo…");
			List<Dictionary<string, object>> nodes = new List<Dictionary<string, object>>
			{
				Node(Refine.Str(cfg, "node_image"), "image", fileName),
				Node(Refine.Str(cfg, "node_prompt"), "text", prompt),
				Node(Refine.Str(cfg, "node_scale"), "value", scale)
			};
			if (Refine.Str(cfg, "node_seed").Length > 0)
			{
				nodes.Add(Node(Refine.Str(cfg, "node_seed"), "seed", Seed.ToString(CultureInfo.InvariantCulture)));
			}
			if (Refine.Str(cfg, "node_seed_refine").Length > 0)
			{
				nodes.Add(Node(Refine.Str(cfg, "node_seed_refine"), "noise_seed", Seed.ToString(CultureInfo.InvariantCulture)));
			}
			if (text != null)
			{
				nodes.Add(Node(siteNode, "image", text));
			}
			if (appId.Length == 0)
			{
				HashSet<string> ids;
				try
				{
					ids = await client.WorkflowNodeIds(Refine.Str(cfg, "workflow_id"), ct).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (RHException)
				{
					ids = new HashSet<string>();
				}
				if (ids.Count > 0)
				{
					if (!ids.Contains(Refine.Str(cfg, "node_image")) || !ids.Contains(Refine.Str(cfg, "node_prompt")))
					{
						throw new RHException(string.Format("Ese Workflow ID no es el flujo de Refine AI.ken (no tiene los nodos {0} y {1}). Revisa el ID en Cuenta.", Refine.Str(cfg, "node_image"), Refine.Str(cfg, "node_prompt")));
					}
					List<Dictionary<string, object>> source = nodes.Where((Dictionary<string, object> n) => !ids.Contains(Refine.Str(n, "nodeId"))).ToList();
					nodes = nodes.Where((Dictionary<string, object> n) => ids.Contains(Refine.Str(n, "nodeId"))).ToList();
					if (siteReal && source.Any((Dictionary<string, object> n) => Refine.Str(n, "nodeId") == siteNode))
					{
						Note = "Tu flujo no tiene el nodo de foto del lugar: se generó sin ella. Sube el flujo nuevo.";
					}
				}
			}
			else
			{
				List<string[]> exposed;
				try
				{
					exposed = await client.AppFields(appId, ct).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (RHException)
				{
					exposed = new List<string[]>();
				}
				if (exposed.Count > 0)
				{
					List<Dictionary<string, object>> list = nodes.Where((Dictionary<string, object> n) => exposed.Any((string[] e) => e[0] == Refine.Str(n, "nodeId") && e[1] == Refine.Str(n, "fieldName"))).ToList();
					if (!list.Any((Dictionary<string, object> n) => Refine.Str(n, "fieldName") == "image"))
					{
						throw new RHException("La AI App no permite cambiar la imagen de entrada.");
					}
					// la 2.ª variación (refinado) es opcional en la app: si no está expuesta, la app usa la suya fija
					if (nodes.Any((Dictionary<string, object> n) => !list.Contains(n) && Refine.Str(n, "nodeId") != Refine.Str(cfg, "node_seed_refine")))
					{
						Note = "La AI App no permite cambiar algunos campos (se usa lo que tiene guardado).";
					}
					nodes = list;
				}
				else
				{
					// sin la lista de campos de la app: no se manda la 2.ª variación (la app suele no exponerla)
					nodes = nodes.Where((Dictionary<string, object> n) => Refine.Str(n, "nodeId") != Refine.Str(cfg, "node_seed_refine")).ToList();
				}
			}
			List<object> list2 = nodes.Cast<object>().ToList();
			double limit = (double)Refine.IntOf(cfg, "timeout_minutes", 30) * 60.0;
			Stopwatch sw = Stopwatch.StartNew();
			Tuple<string, string> tuple2;
			while (true)
			{
				try
				{
					Tuple<string, string> tuple = ((appId.Length != 0) ? (await client.RunApp(appId, list2, ct).ConfigureAwait(continueOnCapturedContext: false)) : (await client.CreateTask(Refine.Str(cfg, "workflow_id"), list2, ct).ConfigureAwait(continueOnCapturedContext: false)));
					tuple2 = tuple;
				}
				catch (RHException ex4)
				{
					if (!ex4.Code.HasValue || !Refine.QueueFullCodes.Contains(ex4.Code.Value))
					{
						throw;
					}
					double totalSeconds = sw.Elapsed.TotalSeconds;
					if (totalSeconds > limit)
					{
						throw new RHException($"Tu cola de RunningHub siguió llena durante {(int)(limit / 60.0)} min");
					}
					listener.OnPhase("WAIT_SLOT", (int)totalSeconds, 0);
					Progress("Tu cola de RunningHub está llena (otra tarea en curso). Reintento en 30 s…  " + Refine.FmtSecs(totalSeconds));
					await Delay(30.0, ct).ConfigureAwait(continueOnCapturedContext: false);
					continue;
				}
				break;
			}
			TaskId = tuple2.Item1;
			SentNodes = (from Dictionary<string, object> n in list2
				select Convert.ToString(n["nodeId"])).ToList();
			Refine.LogEvent(string.Format("Tarea {0} creada · {1} · nodos {2}", TaskId, (appId.Length == 0) ? ("flujo " + Refine.Str(cfg, "workflow_id")) : ("app " + appId), string.Join(", ", (from Dictionary<string, object> n in list2
				select n["nodeId"]?.ToString() + "=" + (((string)n["fieldName"] == "image") ? n["fieldValue"] : n["fieldName"])).ToArray())));
			string warn = string.Join(" ", new string[2] { Note, tuple2.Item2 }.Where((string x) => !string.IsNullOrEmpty(x)).ToArray());
			if (warn.Length > 0)
			{
				Progress(warn);
			}
			Stopwatch last = Stopwatch.StartNew();
			double queueLimit = Math.Max(limit, 3600.0);
			int poll = Math.Max(2, Refine.IntOf(cfg, "poll_seconds", 5));
			while (true)
			{
				ct.ThrowIfCancellationRequested();
				string text2;
				try
				{
					text2 = await client.TaskStatus(TaskId, ct).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (RHException ex5)
				{
					if (ex5.Code.HasValue && Refine.StillWorkingCodes.TryGetValue(ex5.Code.Value, out var value))
					{
						text2 = value;
					}
					else
					{
						Progress("Reintentando… (" + ex5.Message + ")");
						text2 = "RETRY";
					}
				}
				double totalSeconds2 = last.Elapsed.TotalSeconds;
				last.Restart();
				if (text2 == "QUEUED")
				{
					QueueSecs += totalSeconds2;
				}
				else if (text2 == "RUNNING")
				{
					RunSecs += totalSeconds2;
				}
				if (text2 == "SUCCESS")
				{
					break;
				}
				if (text2 == "FAILED")
				{
					Dictionary<string, object> dictionary = await client.TaskFailure(TaskId).ConfigureAwait(continueOnCapturedContext: false);
					Failure = new Dictionary<string, object>(dictionary);
					Failure["task_id"] = TaskId;
					string text3 = MiniJson.Serialize(dictionary);
					Refine.LogEvent("Tarea " + TaskId + " FALLÓ: " + ((text3.Length > 4000) ? text3.Substring(0, 4000) : text3));
					throw new RHException(Refine.DescribeFailure(dictionary, cfg));
				}
				if (RunSecs > limit || QueueSecs > queueLimit)
				{
					throw new RHException($"Se superó el tiempo de espera ({Refine.FmtSecs(QueueSecs)} en cola, {Refine.FmtSecs(RunSecs)} generando)");
				}
				if (text2 != "RETRY")
				{
					listener.OnPhase(text2, (int)QueueSecs, (int)RunSecs);
					if (!Refine.StatusEs.TryGetValue(text2, out var value2))
					{
						value2 = text2;
					}
					value2 = value2 + "  " + Refine.FmtSecs((text2 == "QUEUED") ? QueueSecs : RunSecs);
					Progress((warn.Length > 0) ? (value2 + "\n" + warn) : value2);
				}
				await Delay(poll, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			Progress("Descargando resultado…");
			string text4 = Refine.Str(RunningHubClient.PickOutput(await client.TaskOutputs(TaskId, ct).ConfigureAwait(continueOnCapturedContext: false), Refine.Str(cfg, "node_save")) ?? throw new RHException("La tarea terminó pero no devolvió ninguna imagen" + ((warn.Length > 0) ? (". " + warn) : "")), "fileUrl");
			string text5 = Path.GetExtension(text4.Split('?')[0]);
			if (string.IsNullOrEmpty(text5))
			{
				text5 = ".png";
			}
			string target = Path.Combine(Path.GetDirectoryName(dest), Path.GetFileNameWithoutExtension(dest) + text5);
			await client.Download(text4, target, ct).ConfigureAwait(continueOnCapturedContext: false);
			listener.OnPhase("DONE", (int)QueueSecs, (int)RunSecs);
			return target;
		}
	}
}
