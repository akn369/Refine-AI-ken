using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIken.Refine
{
	public class DownloadWatcher
	{
		public readonly string Dir;

		private readonly DateTime since;

		private readonly Dictionary<string, DateTime> before = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, long> sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

		public DownloadWatcher(string dir, DateTime since)
		{
			Dir = dir;
			this.since = since;
			foreach (string item in List())
			{
				try
				{
					before[item] = File.GetLastWriteTime(item);
				}
				catch (Exception)
				{
				}
			}
		}

		private IEnumerable<string> List()
		{
			try
			{
				return Directory.Exists(Dir) ? Directory.GetFiles(Dir).Where(WebRun.IsImage).ToArray() : new string[0];
			}
			catch (Exception)
			{
				return new string[0];
			}
		}

		public string Poll()
		{
			foreach (string item in List())
			{
				try
				{
					DateTime lastWriteTime = File.GetLastWriteTime(item);
					if (before.TryGetValue(item, out var value) && lastWriteTime <= value)
					{
						continue;
					}
					if (lastWriteTime < since.AddSeconds(-5.0) && !before.ContainsKey(item))
					{
						before[item] = lastWriteTime;
						continue;
					}
					long length = new FileInfo(item).Length;
					if (length > 0 && sizes.TryGetValue(item, out var value2) && value2 == length && CanRead(item))
					{
						before[item] = lastWriteTime;
						sizes.Remove(item);
						return item;
					}
					sizes[item] = length;
				}
				catch (Exception)
				{
				}
			}
			return null;
		}

		private static bool CanRead(string f)
		{
			try
			{
				using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					return true;
				}
			}
			catch (Exception)
			{
				return false;
			}
		}
	}
}
