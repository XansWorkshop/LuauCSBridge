#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.API;
using Luau.API.Compiler;
using Luau.API.Debugging;

namespace Luau {
	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuauState.AllowEnvironmentAccess = false;
			LuauCSBridgeLoader.Initialize(null, [], null);

			StringBuilder sb = new StringBuilder();
			StringWriter writer = new StringWriter(sb);
			TypeFileGenerator generator = new TypeFileGenerator {
				EnglishifyNames = true
			};
			generator.WriteLuauLSPTypeDefs(writer);

			File.WriteAllText(@"F:\Users\Xan\source\godot\luau_cs_bridge\TypeDefs\test.d", sb.ToString());

			LuauState.OnLogAny += Log;
		}

		private void Log(LuauState state, LuauState.LogKind kind, string message, LuauDebugInfo where) {
			GD.Print(LuauState.AssembleDefaultLogMessageFormat(kind, where.ProgramName, where.FunctionName, where.CurrentLine, message));
		}

		void TestingFunction() {
			throw new Exception("Oh no, I threw an exception!");
		}

		static void TestingFunction2() {
			Console.WriteLine("Static again, but named this time.");
		}

		public override unsafe void _Ready() {
			FileInfo testScript = new FileInfo(@"F:\Users\Xan\source\godot\luau_cs_bridge\testscript.luau");

			CompilerOptions compilerOptions = new CompilerOptions {
				OptimizedLibraries = [
					new OptLibTest()
				]
			};

			LuauScript script = new LuauScript(testScript, compilerOptions);
			LuauState state = script.State;
			Action test = static delegate {
				GD.Print("Initial");
			};
			test += TestingFunction;
			test += static delegate {
				GD.Print("Static again");
			};
			test += static delegate {
				GD.Print("Static again");
			};
			test += TestingFunction2;
			state.Push(test);
			state.RawSetField(LuauState.LUA_GLOBALSINDEX, "testfunc");
			try {
				script.Run();
			} catch { }

			/*
			LuauScript script = new LuauScript(testScript, compilerOptions);
			LuauState state = script.State;
			state.Push(static delegate (object someValue, int someNumber) {

			});

			int top = state.GetTop();
			state.PushString("This is the original string.");
			state.RawSetField(LuauState.LUA_ENVIRONINDEX, "EnvThing");
			try {
				script.Run();
			} catch { }
			*/

		}

		[UnmanagedCallersOnly]
		private static unsafe int EnvironUpvalue(PLuaState L) {
			using LuauState state = new LuauState(L);

			// _ENV[1] += 1
			state.RawGetI(LuauState.LUA_ENVIRONINDEX, 1);
			double envIndex1 = state.ToNumberImplicit(-1);
			state.PushNumber(envIndex1 + 1);
			state.RawSetI(LuauState.LUA_ENVIRONINDEX, 1);

			// someCapturedVariable += 1
			double upvalue = state.ToNumberImplicit(LuauState.UpvalueIndex(1));
			state.PushNumber(upvalue + 1);
			state.Replace(LuauState.UpvalueIndex(1));

			// Return both
			state.PushNumber(envIndex1);
			state.PushNumber(upvalue);
			return 2;
		}

		[UnmanagedCallersOnly]
		private static unsafe int SpecialCFunction(PLuaState L) {
			using LuauState state = new LuauState(L);

			state.GetFunctionEnvironment(1);
			state.CloneTable(-1);
			state.Replace(-2);
			state.PushString("If you can read this, we win.");
			state.SetField(-2, "someEnvVar");
			state.SetFunctionEnvironment(1);

			state.Call(0, 0);

			;
			return 0;
		}

		[UnmanagedCallersOnly]
		private static unsafe int Subscriber(PLuaState L) {
			using LuauState state = new LuauState(L);

			state.GetField(LuauState.LUA_ENVIRONINDEX, "script");
			string well = state.ToStringRich(-1, true);

			return 0;
		}

		private class OptLibTest : OptimizedLibrary {
			public override string Name { get; } = "XansTools";

			protected internal override BytecodeType TypeOfMember(string memberName) {
				return memberName switch {
					"FunnyNumber" => BytecodeType.Integer,
					_ => BytecodeType.Invalid
				};
			}

			protected internal override void DeclareConstant(string memberName, BytecodeConstantHandle constant) {
				if (memberName == "FunnyNumber") {
					constant.SetInteger(69420);
				}
			}
		}

	}
}
#endif