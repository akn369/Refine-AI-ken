using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIken.Refine.ArchicadApp
{
	public static class AcApi
	{
		public static int FirstPort = 19723;

		public static int LastPort = 19744;

		public const string MinTapir = "1.7.2";

		public const string TapirUrl = "https://github.com/ENZYME-APD/tapir-archicad-automation/releases/latest";

		private static readonly HttpClient http = MakeClient();

		private static HttpClient MakeClient()
		{
			HttpClient httpClient = new HttpClient(new HttpClientHandler
			{
				UseProxy = false
			});
			httpClient.Timeout = Timeout.InfiniteTimeSpan;
			httpClient.DefaultRequestHeaders.ConnectionClose = true;
			return httpClient;
		}

		public static Dictionary<string, object> Call(int port, string command, Dictionary<string, object> parameters, int timeoutMs)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object> { { "command", command } };
			if (parameters != null)
			{
				dictionary["parameters"] = parameters;
			}
			string json = null;
			string content = MiniJson.Serialize(dictionary);
			int num = 0;
			while (true)
			{
				try
				{
					using (CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(timeoutMs))
					{
						using (StringContent content2 = new StringContent(content, Encoding.UTF8, "application/json"))
						{
							using (HttpResponseMessage httpResponseMessage = http.PostAsync("http://127.0.0.1:" + port, content2, cancellationTokenSource.Token).GetAwaiter().GetResult())
							{
								json = httpResponseMessage.Content.ReadAsStringAsync().GetAwaiter().GetResult();
							}
						}
					}
				}
				catch (Exception ex)
				{
					bool flag = ex is TaskCanceledException || ex is OperationCanceledException;
					if (!flag && num == 0)
					{
						Thread.Sleep(150);
						goto IL_010a;
					}
					throw new AcException(flag ? "Archicad no respondió a tiempo (¿hay un diálogo abierto?)." : "No hay conexión con Archicad.", connection: true);
				}
				break;
				IL_010a:
				num++;
			}
			Dictionary<string, object> dictionary2;
			try
			{
				dictionary2 = MiniJson.ParseObject(json);
			}
			catch (Exception)
			{
				throw new AcException("Respuesta no válida de Archicad.", connection: true);
			}
			if (dictionary2 == null)
			{
				throw new AcException("Respuesta vacía de Archicad.", connection: true);
			}
			if (dictionary2.TryGetValue("succeeded", out var value) && value is bool && !(bool)value)
			{
				throw Error(dictionary2);
			}
			if (!dictionary2.TryGetValue("result", out var value2) || !(value2 is Dictionary<string, object>))
			{
				return new Dictionary<string, object>();
			}
			return (Dictionary<string, object>)value2;
		}

		private static AcException Error(Dictionary<string, object> d)
		{
			object value;
			Dictionary<string, object> dictionary = (d.TryGetValue("error", out value) ? (value as Dictionary<string, object>) : null);
			string text = ((dictionary != null) ? Refine.Str(dictionary, "message") : "");
			int code = ((dictionary != null) ? Refine.ParseInt(dictionary.ContainsKey("code") ? dictionary["code"] : null).GetValueOrDefault() : 0);
			return new AcException((text.Length > 0) ? text : "Archicad devolvió un error.", connection: false, code);
		}

		public static Dictionary<string, object> Tapir(int port, string name, Dictionary<string, object> parameters, int timeoutMs)
		{
			Dictionary<string, object> parameters2 = new Dictionary<string, object>
			{
				{
					"addOnCommandId",
					new Dictionary<string, object>
					{
						{ "commandNamespace", "TapirCommand" },
						{ "commandName", name }
					}
				},
				{
					"addOnCommandParameters",
					parameters ?? new Dictionary<string, object>()
				}
			};
			object value;
			Dictionary<string, object> dictionary = (Call(port, "API.ExecuteAddOnCommand", parameters2, timeoutMs).TryGetValue("addOnCommandResponse", out value) ? (value as Dictionary<string, object>) : null);
			if (dictionary == null)
			{
				return new Dictionary<string, object>();
			}
			if (dictionary.ContainsKey("error") || (dictionary.TryGetValue("success", out var value2) && value2 is bool && !(bool)value2))
			{
				throw Error(dictionary);
			}
			return dictionary;
		}

		public static bool IsAlive(int port, int timeoutMs)
		{
			try
			{
				object value;
				return Call(port, "API.IsAlive", null, timeoutMs).TryGetValue("isAlive", out value) && value is bool && (bool)value;
			}
			catch (AcException)
			{
				return false;
			}
		}

		public static List<int> Scan(int timeoutMs = 1500)
		{
			List<int> source = Enumerable.Range(FirstPort, LastPort - FirstPort + 1).ToList();
			Task<bool>[] tasks = source.Select((int p) => AliveAsync(p, timeoutMs)).ToArray();
			try
			{
				Task[] tasks2 = tasks;
				Task.WaitAll(tasks2);
			}
			catch (Exception)
			{
			}
			return source.Where((int p, int i) => tasks[i].Status == TaskStatus.RanToCompletion && tasks[i].Result).ToList();
		}

		private static async Task<bool> AliveAsync(int port, int timeoutMs)
		{
			_ = 1;
			try
			{
				using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs))
				{
					using (StringContent content = new StringContent("{\"command\":\"API.IsAlive\"}", Encoding.UTF8, "application/json"))
					{
						using (HttpResponseMessage resp = await http.PostAsync("http://127.0.0.1:" + port, content, cts.Token).ConfigureAwait(continueOnCapturedContext: false))
						{
							Dictionary<string, object> dictionary = MiniJson.ParseObject(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
							object value;
							Dictionary<string, object> dictionary2 = ((dictionary != null && dictionary.TryGetValue("result", out value)) ? (value as Dictionary<string, object>) : null);
							object value2;
							return dictionary2 != null && dictionary2.TryGetValue("isAlive", out value2) && value2 is bool && (bool)value2;
						}
					}
				}
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static int CompareVersions(string a, string b)
		{
			int result;
			Func<string, int[]> obj = (string s) => (from x in (s ?? "").Split('.')
				select int.TryParse(new string(x.TakeWhile(char.IsDigit).ToArray()), out result) ? result : 0).ToArray();
			int[] array = obj(a);
			int[] array2 = obj(b);
			for (int num = 0; num < Math.Max(array.Length, array2.Length); num++)
			{
				int num2 = ((num < array.Length) ? array[num] : 0);
				int num3 = ((num < array2.Length) ? array2[num] : 0);
				if (num2 != num3)
				{
					return num2.CompareTo(num3);
				}
			}
			return 0;
		}
	}
}
