using System;

namespace DoW4CustomMaps;

internal sealed class RecipeException : Exception
{
	public RecipeException(string message)
		: base(message)
	{
	}
}
