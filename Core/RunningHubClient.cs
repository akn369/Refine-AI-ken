using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIken.Refine
{
	public class RunningHubClient
	{
		private static HttpClient http;

		private static readonly object Lock = new object();

		private readonly string apiKey;

		private readonly string baseUrl;

		// tareas lanzadas con la API v2 de AI Apps (se consultan con /openapi/v2/query)
		private readonly HashSet<string> v2Tasks = new HashSet<string>();

		private static HttpClient Http
		{
			get
			{
				lock (Lock)
				{
					if (http == null)
					{
						try
						{
							ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
						}
						catch (Exception)
						{
						}
						http = new HttpClient
						{
							Timeout = Timeout.InfiniteTimeSpan
						};
					}
					return http;
				}
			}
		}

		public RunningHubClient(string apiKey, string baseUrl)
		{
			this.apiKey = (apiKey ?? "").Trim();
			this.baseUrl = (baseUrl ?? "").TrimEnd('/');
		}

		private HttpRequestMessage Req(HttpMethod m, string url)
		{
			HttpRequestMessage httpRequestMessage = new HttpRequestMessage(m, url);
			if (apiKey.Length > 0)
			{
				httpRequestMessage.Headers.TryAddWithoutValidation("Authorization", "Bearer " + apiKey);
			}
			httpRequestMessage.Headers.TryAddWithoutValidation("User-Agent", "Refine-AI-ken/" + Refine.Version + " (" + Refine.Host + ")");
			return httpRequestMessage;
		}

		private static async Task<string> Send(HttpRequestMessage req, int timeoutSec, CancellationToken ct)
		{
			using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
			{
				cts.CancelAfter(TimeSpan.FromSeconds(timeoutSec));
				HttpResponseMessage httpResponseMessage;
				try
				{
					httpResponseMessage = await Http.SendAsync(req, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (OperationCanceledException)
				{
					if (ct.IsCancellationRequested)
					{
						throw;
					}
					throw new RHException("Sin conexión con RunningHub (tiempo de espera agotado)");
				}
				catch (HttpRequestException ex2)
				{
					throw new RHException("Sin conexión con RunningHub (" + ((ex2.InnerException != null) ? ex2.InnerException.Message : ex2.Message) + ")");
				}
				using (httpResponseMessage)
				{
					if (httpResponseMessage.StatusCode != HttpStatusCode.OK)
					{
						throw new RHException("RunningHub respondió HTTP " + (int)httpResponseMessage.StatusCode);
					}
					byte[] bytes = await httpResponseMessage.Content.ReadAsByteArrayAsync().ConfigureAwait(continueOnCapturedContext: false);
					return Encoding.UTF8.GetString(bytes);
				}
			}
		}

		public static object Parse(string raw)
		{
			Dictionary<string, object> dictionary;
			try
			{
				dictionary = MiniJson.ParseObject(raw);
			}
			catch (Exception)
			{
				throw new RHException("Respuesta no válida de RunningHub");
			}
			if (dictionary == null)
			{
				throw new RHException("Respuesta no válida de RunningHub");
			}
			int? num = Refine.ParseInt(dictionary.ContainsKey("code") ? dictionary["code"] : null);
			if (num != 0)
			{
				string text = ((dictionary.ContainsKey("msg") && dictionary["msg"] != null) ? Convert.ToString(dictionary["msg"]) : "error desconocido");
				string value;
				throw new RHException((num.HasValue && Refine.ErrorsEs.TryGetValue(num.Value, out value)) ? $"{value}  [{text} · código {num}]" : $"RunningHub: {text} (código {num})", num);
			}
			if (!dictionary.ContainsKey("data"))
			{
				return null;
			}
			return dictionary["data"];
		}

		public async Task<object> PostJson(string path, Dictionary<string, object> payload, int timeoutSec = 60, CancellationToken ct = default(CancellationToken))
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>(payload);
			dictionary["apiKey"] = apiKey;
			HttpRequestMessage httpRequestMessage = Req(HttpMethod.Post, baseUrl + path);
			httpRequestMessage.Content = new StringContent(MiniJson.Serialize(dictionary), Encoding.UTF8, "application/json");
			return Parse(await Send(httpRequestMessage, timeoutSec, ct).ConfigureAwait(continueOnCapturedContext: false));
		}

		public async Task<string> UploadImage(string path, CancellationToken ct = default(CancellationToken))
		{
			MultipartFormDataContent multipartFormDataContent = new MultipartFormDataContent("----RefineAIken" + Guid.NewGuid().ToString("N"));
			multipartFormDataContent.Add(new StringContent(apiKey), "apiKey");
			multipartFormDataContent.Add(new StringContent("input"), "fileType");
			ByteArrayContent byteArrayContent = new ByteArrayContent(File.ReadAllBytes(path));
			string text = Path.GetExtension(path).ToLowerInvariant();
			byteArrayContent.Headers.ContentType = new MediaTypeHeaderValue((text == ".png") ? "image/png" : "image/jpeg");
			multipartFormDataContent.Add(byteArrayContent, "file", Path.GetFileName(path));
			HttpRequestMessage httpRequestMessage = Req(HttpMethod.Post, baseUrl + "/task/openapi/upload");
			httpRequestMessage.Content = multipartFormDataContent;
			string obj = ((Parse(await Send(httpRequestMessage, 180, ct).ConfigureAwait(continueOnCapturedContext: false)) is Dictionary<string, object> dictionary && dictionary.ContainsKey("fileName")) ? Convert.ToString(dictionary["fileName"]) : null);
			if (string.IsNullOrEmpty(obj))
			{
				throw new RHException("RunningHub no devolvió el nombre del archivo subido");
			}
			return obj;
		}

		public static Tuple<string, string> TaskFrom(object data)
		{
			Dictionary<string, object> dictionary = data as Dictionary<string, object>;
			string text = ((dictionary != null && dictionary.ContainsKey("taskId")) ? Convert.ToString(dictionary["taskId"], CultureInfo.InvariantCulture) : null);
			if (string.IsNullOrEmpty(text))
			{
				throw new RHException("RunningHub no devolvió un ID de tarea");
			}
			string item = "";
			string text2 = (dictionary.ContainsKey("promptTips") ? (dictionary["promptTips"] as string) : null);
			if (!string.IsNullOrEmpty(text2))
			{
				try
				{
					Dictionary<string, object> dictionary2 = MiniJson.ParseObject(text2);
					Dictionary<string, object> dictionary3 = ((dictionary2 != null && dictionary2.ContainsKey("node_errors")) ? (dictionary2["node_errors"] as Dictionary<string, object>) : null);
					if (dictionary3 != null && dictionary3.Count > 0)
					{
						item = "Aviso: RunningHub reportó problemas en los nodos " + string.Join(", ", dictionary3.Keys.ToArray());
					}
				}
				catch (Exception)
				{
				}
			}
			return Tuple.Create(text, item);
		}

		public async Task<Tuple<string, string>> CreateTask(string workflowId, List<object> nodes, CancellationToken ct)
		{
			return TaskFrom(await PostJson("/task/openapi/create", new Dictionary<string, object>
			{
				{
					"workflowId",
					(workflowId ?? "").Trim()
				},
				{ "nodeInfoList", nodes }
			}, 60, ct).ConfigureAwait(continueOnCapturedContext: false));
		}

		// AI App: la API v2 de AI Apps (la que usa el Playground de RunningHub); si no la encuentra, la ruta clásica
		public async Task<Tuple<string, string>> RunApp(string appId, List<object> nodes, CancellationToken ct)
		{
			try
			{
				return await RunAppV2(appId, nodes, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (RHException ex) when (!ex.Code.HasValue || ex.Code == 901 || ex.Code == 404)
			{
				try
				{
					return await RunAppClassic(appId, nodes, ct).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (RHException ex2) when (!ex2.Code.HasValue || ex2.Code == 901 || ex2.Code == 404)
				{
					throw ex;
				}
			}
		}

		public bool IsV2(string taskId)
		{
			lock (v2Tasks)
			{
				return taskId != null && v2Tasks.Contains(taskId);
			}
		}

		public async Task<Tuple<string, string>> RunAppV2(string appId, List<object> nodes, CancellationToken ct)
		{
			HttpRequestMessage req = Req(HttpMethod.Post, baseUrl + "/openapi/v2/run/ai-app/" + Uri.EscapeDataString((appId ?? "").Trim()));
			// mismo formato que el Playground: cada campo con "description" y los valores como texto
			List<object> list = nodes.OfType<Dictionary<string, object>>().Select((Dictionary<string, object> n) => (object)new Dictionary<string, object>
			{
				{ "nodeId", Refine.Str(n, "nodeId") },
				{ "fieldName", Refine.Str(n, "fieldName") },
				{ "fieldValue", Refine.Str(n, "fieldValue") },
				{ "description", null }
			}).ToList();
			string body = MiniJson.Serialize(new Dictionary<string, object>
			{
				{ "nodeInfoList", list },
				{ "instanceType", "default" },
				{ "usePersonalQueue", "false" }
			});
			req.Content = new StringContent(body, Encoding.UTF8, "application/json");
			string raw = await Send(req, 60, ct).ConfigureAwait(continueOnCapturedContext: false);
			Tuple<string, string> task;
			try
			{
				task = TaskFrom(ParseV2(raw));
			}
			catch (RHException)
			{
				Refine.LogEvent("AI App v2 " + (appId ?? "").Trim() + " · enviado " + Clip(body, 900) + " · respuesta " + Clip(raw, 600));
				throw;
			}
			lock (v2Tasks)
			{
				v2Tasks.Add(task.Item1);
			}
			return task;
		}

		// La API v2 responde el objeto directo y los errores en errorCode / errorMessage
		public static object ParseV2(string raw)
		{
			Dictionary<string, object> d;
			try
			{
				d = MiniJson.ParseObject(raw);
			}
			catch (Exception)
			{
				d = null;
			}
			if (d == null)
			{
				throw new RHException("Respuesta no válida de RunningHub");
			}
			if (d.ContainsKey("code") && !d.ContainsKey("taskId"))
			{
				return Parse(raw);
			}
			string ec = Refine.Str(d, "errorCode").Trim();
			if (ec.Length > 0 && ec != "0")
			{
				int? n = Refine.ParseInt(ec);
				string msg = Refine.Str(d, "errorMessage");
				if (msg.Length == 0)
				{
					msg = "error desconocido";
				}
				string es;
				throw new RHException((n.HasValue && Refine.ErrorsEs.TryGetValue(n.Value, out es)) ? $"{es}  [{msg} · código {ec}]" : $"RunningHub: {msg} (código {ec})", n);
			}
			return d;
		}

		public async Task<Dictionary<string, object>> QueryV2(string taskId, CancellationToken ct)
		{
			HttpRequestMessage req = Req(HttpMethod.Post, baseUrl + "/openapi/v2/query");
			req.Content = new StringContent(MiniJson.Serialize(new Dictionary<string, object> { { "taskId", taskId } }), Encoding.UTF8, "application/json");
			return (ParseV2(await Send(req, 60, ct).ConfigureAwait(continueOnCapturedContext: false)) as Dictionary<string, object>) ?? new Dictionary<string, object>();
		}

		private static string Clip(string s, int n)
		{
			s = (s ?? "").Replace("\r", " ").Replace("\n", " ");
			return (s.Length > n) ? (s.Substring(0, n) + "…") : s;
		}

		public async Task<Tuple<string, string>> RunAppClassic(string appId, List<object> nodes, CancellationToken ct)
		{
			string text = (appId ?? "").Trim();
			long result;
			object value = (long.TryParse(text, out result) ? ((object)result) : text);
			return TaskFrom(await PostJson("/task/openapi/ai-app/run", new Dictionary<string, object>
			{
				{ "webappId", value },
				{ "nodeInfoList", nodes }
			}, 60, ct).ConfigureAwait(continueOnCapturedContext: false));
		}

		public async Task<List<string[]>> AppFields(string appId, CancellationToken ct)
		{
			return (from i in (((Parse(await Send(Req(HttpMethod.Get, baseUrl + "/api/webapp/apiCallDemo?apiKey=" + Uri.EscapeDataString(apiKey) + "&webappId=" + Uri.EscapeDataString((appId ?? "").Trim())), 20, ct).ConfigureAwait(continueOnCapturedContext: false)) is Dictionary<string, object> dictionary && dictionary.ContainsKey("nodeInfoList")) ? (dictionary["nodeInfoList"] as List<object>) : null) ?? new List<object>()).OfType<Dictionary<string, object>>()
				select new string[2]
				{
					Refine.Str(i, "nodeId"),
					Refine.Str(i, "fieldName")
				}).ToList();
		}

		public async Task<HashSet<string>> WorkflowNodeIds(string workflowId, CancellationToken ct = default(CancellationToken))
		{
			object obj = ((await PostJson("/api/openapi/getJsonApiFormat", new Dictionary<string, object> { 
			{
				"workflowId",
				(workflowId ?? "").Trim()
			} }, 20, ct).ConfigureAwait(continueOnCapturedContext: false) is Dictionary<string, object> dictionary && dictionary.ContainsKey("prompt")) ? dictionary["prompt"] : null);
			if (obj is string)
			{
				try
				{
					obj = MiniJson.Parse((string)obj);
				}
				catch (Exception)
				{
					obj = null;
				}
			}
			return (!(obj is Dictionary<string, object> dictionary2)) ? new HashSet<string>() : new HashSet<string>(dictionary2.Keys);
		}

		public async Task<string> TaskStatus(string taskId, CancellationToken ct)
		{
			if (IsV2(taskId))
			{
				string st = Refine.Str(await QueryV2(taskId, ct).ConfigureAwait(continueOnCapturedContext: false), "status").Trim();
				return (st.Length == 0) ? "FAILED" : st.ToUpperInvariant();
			}
			object obj = await PostJson("/task/openapi/status", new Dictionary<string, object> { { "taskId", taskId } }, 60, ct).ConfigureAwait(continueOnCapturedContext: false);
			if (obj is Dictionary<string, object> dictionary)
			{
				obj = (dictionary.ContainsKey("taskStatus") ? dictionary["taskStatus"] : (dictionary.ContainsKey("status") ? dictionary["status"] : null));
			}
			return ((Convert.ToString(obj) ?? "").Length == 0) ? "FAILED" : Convert.ToString(obj).ToUpperInvariant();
		}

		public async Task<Dictionary<string, object>> TaskFailure(string taskId)
		{
			Dictionary<string, object> reason = new Dictionary<string, object>();
			if (IsV2(taskId))
			{
				try
				{
					Dictionary<string, object> q = await QueryV2(taskId, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
					object fr = q.ContainsKey("failedReason") ? q["failedReason"] : null;
					if (fr is string)
					{
						try
						{
							fr = MiniJson.ParseObject((string)fr);
						}
						catch (Exception)
						{
							fr = new Dictionary<string, object> { { "exception_message", fr } };
						}
					}
					if (fr is Dictionary<string, object>)
					{
						reason = (Dictionary<string, object>)fr;
					}
					if (reason.Count == 0)
					{
						string t = MiniJson.Serialize(q);
						reason["raw"] = (t.Length > 3000) ? t.Substring(0, 3000) : t;
					}
				}
				catch (Exception ex)
				{
					reason["exception_message"] = ex.Message;
				}
				return reason;
			}
			Dictionary<string, object> dictionary;
			try
			{
				Dictionary<string, object> o = new Dictionary<string, object>
				{
					{ "taskId", taskId },
					{ "apiKey", apiKey }
				};
				HttpRequestMessage httpRequestMessage = Req(HttpMethod.Post, baseUrl + "/task/openapi/outputs");
				httpRequestMessage.Content = new StringContent(MiniJson.Serialize(o), Encoding.UTF8, "application/json");
				dictionary = MiniJson.ParseObject(await Send(httpRequestMessage, 30, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (Exception)
			{
				return reason;
			}
			if (dictionary == null)
			{
				return reason;
			}
			Dictionary<string, object> dictionary2 = (dictionary.ContainsKey("data") ? (dictionary["data"] as Dictionary<string, object>) : null);
			object obj = ((dictionary2 != null && dictionary2.ContainsKey("failedReason")) ? dictionary2["failedReason"] : null);
			if (obj is string)
			{
				try
				{
					obj = MiniJson.ParseObject((string)obj);
				}
				catch (Exception)
				{
					obj = new Dictionary<string, object> { { "exception_message", obj } };
				}
			}
			if (obj is Dictionary<string, object>)
			{
				reason = (Dictionary<string, object>)obj;
			}
			int? num = Refine.ParseInt(dictionary.ContainsKey("code") ? dictionary["code"] : null);
			if (reason.Count == 0 && num.HasValue && num.Value != 0)
			{
				reason["exception_message"] = string.Format("{0} (código {1})", dictionary.ContainsKey("msg") ? Convert.ToString(dictionary["msg"]) : "", num);
			}
			if (!reason.ContainsKey("node_id") && !reason.ContainsKey("node_name"))
			{
				string text = MiniJson.Serialize(dictionary);
				reason["raw"] = ((text.Length > 3000) ? text.Substring(0, 3000) : text);
			}
			return reason;
		}

		public async Task<List<Dictionary<string, object>>> TaskOutputs(string taskId, CancellationToken ct)
		{
			if (IsV2(taskId))
			{
				Dictionary<string, object> q = await QueryV2(taskId, ct).ConfigureAwait(continueOnCapturedContext: false);
				List<Dictionary<string, object>> outs = new List<Dictionary<string, object>>();
				foreach (Dictionary<string, object> r in ((q.ContainsKey("results") ? q["results"] as List<object> : null) ?? new List<object>()).OfType<Dictionary<string, object>>())
				{
					string url = Refine.Str(r, "url");
					if (url.Length == 0)
					{
						url = Refine.Str(r, "outputUrl");
					}
					string type = Refine.Str(r, "outputType");
					if (type.Length == 0)
					{
						string path = url.Split('?')[0];
						int dot = path.LastIndexOf('.');
						type = (dot >= 0) ? path.Substring(dot + 1) : "png";
					}
					outs.Add(new Dictionary<string, object>
					{
						{ "fileUrl", url },
						{ "fileType", type },
						{ "nodeId", Refine.Str(r, "nodeId") }
					});
				}
				return outs;
			}
			return (!(await PostJson("/task/openapi/outputs", new Dictionary<string, object> { { "taskId", taskId } }, 60, ct).ConfigureAwait(continueOnCapturedContext: false) is List<object> source)) ? new List<Dictionary<string, object>>() : source.OfType<Dictionary<string, object>>().ToList();
		}

		public async Task<Dictionary<string, object>> AccountStatus(CancellationToken ct = default(CancellationToken))
		{
			Dictionary<string, object> obj = ((await PostJson("/uc/openapi/accountStatus", new Dictionary<string, object> { { "apikey", apiKey } }, 20, ct).ConfigureAwait(continueOnCapturedContext: false)) as Dictionary<string, object>) ?? new Dictionary<string, object>();
			Refine.LogAccount(obj);
			return obj;
		}

		public async Task CancelTask(string taskId)
		{
			try
			{
				await PostJson("/task/openapi/cancel", new Dictionary<string, object> { { "taskId", taskId } }, 15).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception)
			{
			}
		}

		public async Task<string> Download(string url, string dest, CancellationToken ct)
		{
			HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, url);
			httpRequestMessage.Headers.TryAddWithoutValidation("User-Agent", "Refine-AI-ken/" + Refine.Version + " (" + Refine.Host + ")");
			try
			{
				using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
				{
					cts.CancelAfter(TimeSpan.FromMinutes(5.0));
					using (HttpResponseMessage res = await Http.SendAsync(httpRequestMessage, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(continueOnCapturedContext: false))
					{
						if (res.StatusCode != HttpStatusCode.OK)
						{
							throw new RHException("No se pudo descargar el resultado (HTTP " + (int)res.StatusCode + ")");
						}
						using (Stream s = await res.Content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false))
						{
							using (FileStream f = File.Create(dest))
							{
								await s.CopyToAsync(f, 65536, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
							}
						}
					}
				}
			}
			catch (RHException)
			{
				throw;
			}
			catch (OperationCanceledException)
			{
				if (ct.IsCancellationRequested)
				{
					throw;
				}
				throw new RHException("No se pudo descargar el resultado (tiempo agotado)");
			}
			catch (Exception ex3)
			{
				throw new RHException("No se pudo descargar el resultado (" + ex3.Message + ")");
			}
			return dest;
		}

		public static Dictionary<string, object> PickOutput(List<Dictionary<string, object>> outputs, string saveNode)
		{
			List<Dictionary<string, object>> source = outputs.Where((Dictionary<string, object> o) => Refine.Str(o, "fileUrl").Length > 0 && new string[4] { "png", "jpg", "jpeg", "webp" }.Contains(((o.ContainsKey("fileType") && o["fileType"] != null) ? Convert.ToString(o["fileType"]) : "png").ToLowerInvariant())).ToList();
			return source.FirstOrDefault((Dictionary<string, object> o) => Refine.Str(o, "nodeId") == saveNode) ?? source.LastOrDefault();
		}
	}
}
