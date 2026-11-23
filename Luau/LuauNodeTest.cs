#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.API;

namespace Luau {
	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuauCSBridge.Initialize(null, []);
			LuauState.OnLogPrint += Log;
			LuauState.OnLogWarning += Log;
			LuauState.OnLogError += Log;
		}

		private static void Log(LuauState arg1, string arg2) {
			GD.Print(arg2);
		}

		public override unsafe void _Ready() {
			FileInfo testScript = new FileInfo(@"F:\Users\Xan\source\godot\luau_cs_bridge\testscript.luau");

			LuauScript script = new LuauScript(testScript);
			LuauState state = script.State;
			script.Run();

		}

		[UnmanagedCallersOnly]
		private static unsafe int EnvironUpvalue(PLuaState L) {
			using LuauState state = new LuauState(L);

			// _ENV[1] += 1
			state.RawGetI(LuauState.LUA_ENVIRONINDEX, 1);
			double envIndex1 = state.ToNumber(-1);
			state.PushNumber(envIndex1 + 1);
			state.RawSetI(LuauState.LUA_ENVIRONINDEX, 1);

			// someCapturedVariable += 1
			double upvalue = state.ToNumber(LuauState.UpvalueIndex(1));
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

	}
}
#endif