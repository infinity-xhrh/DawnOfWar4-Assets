using System;
using System.Collections.Generic;
using System.Globalization;

namespace WraithKnight;

// Versioned content-reveal receipts share the native command stream with C30.
// No targets, seats or clocks are inferred from presentation state.
internal static class OrderRules {
    internal const int Leave=4, Return=5;
    internal static bool ValidPoint(float x,float y) =>
        float.IsFinite(x) && float.IsFinite(y) && Math.Abs(x)<=8192 && Math.Abs(y)<=8192;
    internal static bool Owner(bool registered,int sender,int owner,bool alive,bool knight) =>
        registered && sender==owner && alive && knight;
    internal static string Encode(int action,uint nonce) =>
        FormattableString.Invariant($"WK1.{action}.{nonce:X8}");
    internal static bool Decode(string wire,out int action,out uint nonce){
        action=0;nonce=0;
        if(wire==null || wire.Length!=14 || !wire.StartsWith("WK1.",StringComparison.Ordinal) ||
           wire[5]!='.' || wire[4]<'1' || wire[4]>'5')return false;
        action=wire[4]-'0';
        return uint.TryParse(wire.AsSpan(6),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out nonce) &&
               nonce>0 && string.Equals(Encode(action,nonce),wire,StringComparison.Ordinal);
    }
    internal sealed class Receipts {
        readonly Dictionary<(int side,int actor),uint> last=new();
        internal bool Accept(int side,int actor,uint nonce){
            var key=(side,actor);
            if(nonce==0 || actor<=0 || (last.TryGetValue(key,out uint before) && nonce<=before))return false;
            last[key]=nonce;
            return true;
        }
        internal void Clear()=>last.Clear();
    }
}
