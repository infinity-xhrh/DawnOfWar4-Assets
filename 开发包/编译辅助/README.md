# F2 本机编译兼容说明

适用于 `plugins/F2SelectAll/Build.ps1` 在同版游戏的本机 interop 上出现 `CS0656`，且缺失的成员是 `NullableAttribute..ctor`、`NullableContextAttribute..ctor` 的情况。本机的 UnityEngine.CoreModule 引用声明了这两个类型，但没有相应构造器。其他错误请先核对游戏版本、.NET 6 引用包与编译器。

1. 使用开发包中原始 `Build.ps1`，用 `-Destination` 指定游戏外的新目录。如果编译正常，直接使用原脚本的测试流程。
2. 若出现上述问题，保留生成的 `F2SelectAll.rsp`。将[仅编译用的声明](NullableMetadata.cs)下载到独立的临时目录，与源码和游戏目录分开。下面以 PowerShell 为例，用实际路径替换前三行。

~~~powershell
$csc = 'D:\Tools\Roslyn\bincore\csc.dll'
$rsp = 'D:\Build\F2\F2SelectAll.rsp'
$metadata = 'D:\Build\NullableMetadata.cs'
dotnet --roll-forward Major $csc -noconfig ("@" + $rsp) $metadata
~~~

此方式只补充 C# 编译所需的元数据声明，保留原引用文件。输出位置由响应文件指定。编译测试结果不代表可替换玩家版本，也没有验证实机按键行为。请勿将编译辅助文件或重编译 DLL 叠加到联机环境。
