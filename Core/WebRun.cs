using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace AIken.Refine
{
	public static class WebRun
	{
		public static readonly string[] ImageExts = new string[4] { ".png", ".jpg", ".jpeg", ".webp" };

		public static string DownloadsOverride;

		public static string WorkflowUrl(Dictionary<string, object> cfg)
		{
			// tu propio workflow si lo tienes; si no, el workflow público de Refine AI.ken
			string text = Refine.Str(cfg, "workflow_id").Trim();
			if (text.Length == 0)
			{
				text = Refine.Str(cfg, "web_workflow_id").Trim();
			}
			string text2 = Refine.Str(cfg, "site_url").Trim().TrimEnd('/');
			if (text2.Length == 0)
			{
				text2 = "https://www.runninghub.ai";
			}
			if (text.Length <= 0)
			{
				return text2;
			}
			return text2 + "/workflow/" + text;
		}

		[DllImport("shell32.dll")]
		private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);

		public static string DownloadsDir()
		{
			if (!string.IsNullOrEmpty(DownloadsOverride))
			{
				return DownloadsOverride;
			}
			try
			{
				if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0u, IntPtr.Zero, out var path) == 0)
				{
					string text = Marshal.PtrToStringUni(path);
					Marshal.FreeCoTaskMem(path);
					if (!string.IsNullOrEmpty(text) && Directory.Exists(text))
					{
						return text;
					}
				}
			}
			catch (Exception)
			{
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
		}

		public static bool IsImage(string path)
		{
			return ImageExts.Contains((Path.GetExtension(path) ?? "").ToLowerInvariant());
		}
	}
}
