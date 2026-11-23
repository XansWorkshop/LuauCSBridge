@ECHO OFF
SET DOTNETVERSION=10.0.15
C:\Users\Eti\.dotnet\tools\ilverify.exe -r "C:\Program Files\dotnet\shared\Microsoft.NETCore.App\%DOTNETVERSION%\*.dll" -r "F:\Users\Xan\source\godot\luau_cs_bridge\.godot\mono\temp\bin\Debug\*.dll" "F:\Users\Xan\source\godot\luau_cs_bridge\debug_luau_adapter_assembly.dll" > ILVERIFY_RESULT.TXT