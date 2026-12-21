using System;
using System.Collections.Generic;
using System.IO;

namespace DoW4CustomMaps;

internal static class Diag
{
	internal static string Dir;

	private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

	internal static string LogPath => Path.Combine(Dir, "custommaps.log");

	internal static void Log(string line)
	{
		try
		{
			File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + "\n");
		}
		catch
		{
		}
	}

	internal static void LogFew(string category, string line, int max = 12)
	{
		Counts.TryGetValue(category, out var value);
		Counts[category] = value + 1;
		if (value < max)
		{
			Log(category + ": " + line);
		}
	}
}
