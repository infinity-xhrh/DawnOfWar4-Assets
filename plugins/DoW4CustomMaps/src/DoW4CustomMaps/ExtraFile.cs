namespace DoW4CustomMaps;

internal sealed class ExtraFile
{
	internal string Name;

	internal string Content;

	internal Map Owner;

	internal bool Failed;

	internal bool Ready => Content != null;
}
