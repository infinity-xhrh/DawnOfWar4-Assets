// Optional compiler-only definitions for generated Unity references without attribute constructors.
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.All, Inherited = false)]
    internal sealed class NullableAttribute : System.Attribute
    {
        public readonly byte[] NullableFlags;
        public NullableAttribute(byte flag) { NullableFlags = new[] { flag }; }
        public NullableAttribute(byte[] flags) { NullableFlags = flags; }
    }

    [System.AttributeUsage(System.AttributeTargets.All, Inherited = false)]
    internal sealed class NullableContextAttribute : System.Attribute
    {
        public readonly byte Flag;
        public NullableContextAttribute(byte value) { Flag = value; }
    }
}
