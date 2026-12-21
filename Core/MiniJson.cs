using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AIken.Refine
{
	public static class MiniJson
	{
		private sealed class Parser
		{
			private readonly string s;

			private int i;

			public bool End => i >= s.Length;

			public Parser(string text)
			{
				s = text;
			}

			public void Ws()
			{
				while (i < s.Length && char.IsWhiteSpace(s[i]))
				{
					i++;
				}
			}

			public object Value()
			{
				Ws();
				if (End)
				{
					throw new FormatException("JSON: fin inesperado");
				}
				char c = s[i];
				switch (c)
				{
				case '{':
					return Obj();
				case '[':
					return Arr();
				case '"':
					return Str();
				case 't':
					if (s.Substring(i).StartsWith("true"))
					{
						i += 4;
						return true;
					}
					break;
				}
				if (c == 'f' && s.Substring(i).StartsWith("false"))
				{
					i += 5;
					return false;
				}
				if (c == 'n' && s.Substring(i).StartsWith("null"))
				{
					i += 4;
					return null;
				}
				return Num();
			}

			private Dictionary<string, object> Obj()
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				i++;
				Ws();
				if (i < s.Length && s[i] == '}')
				{
					i++;
					return dictionary;
				}
				while (true)
				{
					Ws();
					string key = Str();
					Ws();
					if (i >= s.Length || s[i] != ':')
					{
						throw new FormatException("JSON: falta ':'");
					}
					i++;
					dictionary[key] = Value();
					Ws();
					if (i >= s.Length || s[i] != ',')
					{
						break;
					}
					i++;
				}
				if (i < s.Length && s[i] == '}')
				{
					i++;
					return dictionary;
				}
				throw new FormatException("JSON: objeto mal cerrado");
			}

			private List<object> Arr()
			{
				List<object> list = new List<object>();
				i++;
				Ws();
				if (i < s.Length && s[i] == ']')
				{
					i++;
					return list;
				}
				while (true)
				{
					list.Add(Value());
					Ws();
					if (i >= s.Length || s[i] != ',')
					{
						break;
					}
					i++;
				}
				if (i < s.Length && s[i] == ']')
				{
					i++;
					return list;
				}
				throw new FormatException("JSON: lista mal cerrada");
			}

			private string Str()
			{
				if (s[i] != '"')
				{
					throw new FormatException("JSON: se esperaba texto");
				}
				i++;
				StringBuilder stringBuilder = new StringBuilder();
				while (i < s.Length)
				{
					char c = s[i++];
					switch (c)
					{
					case '"':
						return stringBuilder.ToString();
					default:
						stringBuilder.Append(c);
						break;
					case '\\':
					{
						char c2 = s[i++];
						switch (c2)
						{
						case 'n':
							stringBuilder.Append('\n');
							break;
						case 'r':
							stringBuilder.Append('\r');
							break;
						case 't':
							stringBuilder.Append('\t');
							break;
						case 'b':
							stringBuilder.Append('\b');
							break;
						case 'f':
							stringBuilder.Append('\f');
							break;
						case 'u':
							stringBuilder.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
							i += 4;
							break;
						default:
							stringBuilder.Append(c2);
							break;
						}
						break;
					}
					}
				}
				throw new FormatException("JSON: texto sin cerrar");
			}

			private object Num()
			{
				int num = i;
				while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0)
				{
					i++;
				}
				string text = s.Substring(num, i - num);
				if (text.Length == 0)
				{
					throw new FormatException("JSON: valor no válido");
				}
				if (text.IndexOfAny(new char[3] { '.', 'e', 'E' }) < 0 && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
				{
					return result;
				}
				return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
			}
		}

		public static object Parse(string json)
		{
			if (json == null)
			{
				return null;
			}
			Parser parser = new Parser(json);
			object result = parser.Value();
			parser.Ws();
			if (!parser.End)
			{
				throw new FormatException("JSON: texto sobrante");
			}
			return result;
		}

		public static Dictionary<string, object> ParseObject(string json)
		{
			return Parse(json) as Dictionary<string, object>;
		}

		public static string Serialize(object o, bool pretty = false)
		{
			StringBuilder stringBuilder = new StringBuilder();
			Write(stringBuilder, o, pretty, 0);
			return stringBuilder.ToString();
		}

		private static void Indent(StringBuilder sb, bool pretty, int level)
		{
			if (pretty)
			{
				sb.Append('\n');
				sb.Append(' ', level * 2);
			}
		}

		private static void Write(StringBuilder sb, object o, bool pretty, int level)
		{
			if (o == null)
			{
				sb.Append("null");
			}
			else if (o is string)
			{
				WriteStr(sb, (string)o);
			}
			else if (o is bool)
			{
				sb.Append(((bool)o) ? "true" : "false");
			}
			else if (o is int || o is long || o is short || o is byte)
			{
				sb.Append(Convert.ToInt64(o).ToString(CultureInfo.InvariantCulture));
			}
			else if (o is double || o is float || o is decimal)
			{
				double num = Convert.ToDouble(o, CultureInfo.InvariantCulture);
				if (Math.Floor(num) == num && Math.Abs(num) < 1000000000000000.0)
				{
					sb.Append(((long)num).ToString(CultureInfo.InvariantCulture));
				}
				else
				{
					sb.Append(num.ToString("R", CultureInfo.InvariantCulture));
				}
			}
			else if (o is IDictionary dictionary)
			{
				sb.Append('{');
				bool flag = true;
				foreach (DictionaryEntry item in dictionary)
				{
					if (!flag)
					{
						sb.Append(',');
					}
					flag = false;
					Indent(sb, pretty, level + 1);
					WriteStr(sb, Convert.ToString(item.Key, CultureInfo.InvariantCulture));
					sb.Append(pretty ? ": " : ":");
					Write(sb, item.Value, pretty, level + 1);
				}
				if (!flag)
				{
					Indent(sb, pretty, level);
				}
				sb.Append('}');
			}
			else if (o is IEnumerable enumerable)
			{
				sb.Append('[');
				bool flag2 = true;
				foreach (object item2 in enumerable)
				{
					if (!flag2)
					{
						sb.Append(',');
					}
					flag2 = false;
					Indent(sb, pretty, level + 1);
					Write(sb, item2, pretty, level + 1);
				}
				if (!flag2)
				{
					Indent(sb, pretty, level);
				}
				sb.Append(']');
			}
			else
			{
				WriteStr(sb, Convert.ToString(o, CultureInfo.InvariantCulture));
			}
		}

		private static void WriteStr(StringBuilder sb, string s)
		{
			sb.Append('"');
			foreach (char c in s)
			{
				switch (c)
				{
				case '"':
					sb.Append("\\\"");
					continue;
				case '\\':
					sb.Append("\\\\");
					continue;
				case '\n':
					sb.Append("\\n");
					continue;
				case '\r':
					sb.Append("\\r");
					continue;
				case '\t':
					sb.Append("\\t");
					continue;
				}
				if (c < ' ')
				{
					StringBuilder stringBuilder = sb.Append("\\u");
					int num = c;
					stringBuilder.Append(num.ToString("x4"));
				}
				else
				{
					sb.Append(c);
				}
			}
			sb.Append('"');
		}
	}
}
