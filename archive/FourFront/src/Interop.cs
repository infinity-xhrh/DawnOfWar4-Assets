using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;

namespace FourFront;

// Resolve game wrappers only at run time. Never ship any game assembly or map data.
internal static class Api
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                             BindingFlags.Static | BindingFlags.FlattenHierarchy;
    internal static Type Game(string name)
    {
        foreach (var assembly in new[] {"Assembly-CSharp","KingArt.BattleLib.Public","KingArt.GameLib.Public"})
        {
            var t = Assembly.Load(assembly).GetType(name);
            if (t != null) return t;
        }
        throw new TypeLoadException(name);
    }
    internal static MethodInfo Method(Type t, string name, int count)
    {
        for (Type? owner=t; owner!=null; owner=owner.BaseType)
        {
            var methods = owner.GetMethods(All | BindingFlags.DeclaredOnly).Where(m =>
                m.Name==name && m.GetParameters().Length==count && !m.ContainsGenericParameters).ToArray();
            if(methods.Length==1) return methods[0];
            if(methods.Length>1) throw new AmbiguousMatchException(owner.FullName+"."+name+"/"+count);
        }
        throw new MissingMethodException(t.FullName, name+"/"+count);
    }
    internal static object Call(object obj, string name, params object?[] a) =>
        Method(obj.GetType(),name,a.Length).Invoke(obj,a)!;
    static MemberInfo Member(Type t,string name,bool writing=false)
    {
        for (Type? x=t; x!=null; x=x.BaseType)
        {
            var pi=x.GetProperty(name,All | BindingFlags.DeclaredOnly);
            if (pi!=null && (writing ? pi.CanWrite : pi.CanRead)) return pi;
            var fi=x.GetField(name,All | BindingFlags.DeclaredOnly);
            if (fi!=null) return fi;
        }
        throw new MissingMemberException(t.FullName,name);
    }
    internal static object? Maybe(object obj,string name)
    {
        var t = obj as Type ?? obj.GetType();
        var instance = obj is Type ? null : obj;
        var member=Member(t,name);
        return member is PropertyInfo p ? p.GetValue(instance) : ((FieldInfo)member).GetValue(instance);
    }
    internal static object Get(object obj,string name) =>
        Maybe(obj,name) ?? throw new InvalidOperationException(obj.GetType().Name+"."+name+" 尚未就绪");
    internal static void Set(object obj,string name,object? value)
    {
        var member=Member(obj.GetType(),name,true);
        var type=member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;
        if(value is int id && type!=typeof(int))
        {
            if(type.IsEnum) value=Enum.ToObject(type,id);
            else if(type==typeof(byte)||type==typeof(ushort)||type==typeof(short)||type==typeof(uint))
                value=Convert.ChangeType(id,type,CultureInfo.InvariantCulture);
        }
        if (member is PropertyInfo pi) pi.SetValue(obj,value);
        else ((FieldInfo)member).SetValue(obj,value);
    }
    internal static int Int(object obj,string name) => Convert.ToInt32(Get(obj,name));
    internal static string Text(object obj,string name) => Maybe(obj,name)?.ToString() ?? "";
    internal static bool Flag(object obj,string name) => (bool)Get(obj,name);
    internal static object EnumLike(object sample,int val) => Enum.ToObject(sample.GetType(),val);
    internal static object Create(Type type,params object?[] args) =>
        Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,
            null,args,CultureInfo.InvariantCulture) ?? throw new InvalidOperationException(type.Name);
    internal static Pt Point(object obj) => new(Convert.ToSingle(Get(obj,"X")),Convert.ToSingle(Get(obj,"Y")));
    internal static object Vector(object example,Pt v) => Create(example.GetType(),v.X,v.Y);

    internal static object[] Items(object list,int max=64)
    {
        int n = Int(list,"Count");
        Plan.Require(n>=0 && n<=max,"无法确定列表长度");
        var byIndex = Method(list.GetType(),"get_Item",1);
        Plan.Require(byIndex.GetParameters()[0].ParameterType==typeof(int),"需要按索引访问的列表");
        return Enumerable.Range(0,n).Select(i => byIndex.Invoke(list,new object[]{i})!).ToArray();
    }
    internal static object ListLike(object list,IEnumerable<object> items)
    {
        var copy=Create(list.GetType());
        foreach(var item in items) Call(copy,"Add",item);
        return copy;
    }
    internal static object Copy(object original,object copy,params string[] props)
    {
        foreach(var key in props) Set(copy,key,Maybe(original,key));
        return copy;
    }
    internal static string Settings(object slot)
    {
        var modifiers=Get(slot,"ScenarioModifiersConfig");
        string[] keys={"StartingPowerValue","StartingRequisitionValue","StartingWaaaghValue","StartingDominionValue",
            "AllPowerIncomeValue","AllRequisitionIncomeValue","AllDominionIncomeValue","AllWaaaghIncomeValue",
            "PopulationCapValue","HitPointsValue","DamageDealtValue","DamageReceivedValue","ResearchSpeedValue",
            "BaseRequisitionIncomeValue","BasePowerIncomeValue","ResourcePointPowerIncomeValue","ResourcePointRequisitionIncomeValue"};
        return Text(slot,"ChosenDamageModifierLevel")+"|"+string.Join("|",keys.Select(k=>
            Convert.ToSingle(Get(modifiers,k)).ToString("R",CultureInfo.InvariantCulture)));
    }
}
