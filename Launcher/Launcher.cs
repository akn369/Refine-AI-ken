using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

internal static class Launcher
{
	private const string ExeName = "RefineAIken_Archicad.exe";

	private static string FindExe()
	{
		try
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Refine AI.ken\\Archicad"))
			{
				string text = ((registryKey == null) ? null : (registryKey.GetValue("InstallDir") as string));
				if (!string.IsNullOrEmpty(text) && File.Exists(Path.Combine(text, "RefineAIken_Archicad.exe")))
				{
					return Path.Combine(text, "RefineAIken_Archicad.exe");
				}
			}
		}
		catch (Exception)
		{
		}
		string text2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Refine AI.ken Archicad", "RefineAIken_Archicad.exe");
		if (File.Exists(text2))
		{
			return text2;
		}
		string text3 = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "", "RefineAIken_Archicad.exe");
		if (!File.Exists(text3))
		{
			return null;
		}
		return text3;
	}

	private static int Main(string[] args)
	{
		string text = FindExe();
		if (text == null)
		{
			Console.WriteLine("Refine AI.ken no está instalado. Vuelve a ejecutar el instalador de Refine AI.ken para Archicad.");
			return 1;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string text2 in args)
		{
			stringBuilder.Append((stringBuilder.Length > 0) ? " " : "").Append('"').Append(text2.Replace("\"", ""))
				.Append('"');
		}
		try
		{
			Process.Start(new ProcessStartInfo(text, stringBuilder.ToString())
			{
				UseShellExecute = true,
				WorkingDirectory = Path.GetDirectoryName(text)
			});
			Console.WriteLine("Abriendo Refine AI.ken…");
			return 0;
		}
		catch (Exception ex)
		{
			Console.WriteLine("No se pudo abrir Refine AI.ken: " + ex.Message);
			return 1;
		}
	}
}
