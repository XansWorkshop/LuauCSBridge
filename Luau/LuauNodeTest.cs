#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Godot;

using Luau.API;

namespace Luau {
	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuauCSBridge.Initialize([], []);
			LuauState.OnLogPrint += Log;
			LuauState.OnLogWarning += Log;
			LuauState.OnLogError += Log;
		}

		private void Log(LuauState arg1, string arg2) {
			GD.Print(arg2);
		}

		public override void _Ready() {
			FileInfo testScript = new FileInfo(@"F:\Users\Xan\source\godot\luau_cs_bridge\testscript.luau");
			// FileInfo testRequiredScript = new FileInfo(@"F:\Users\Xan\source\godot\luau_cs_bridge\testrequiredscript.luau");

			LuauScript script = new LuauScript(testScript);
			script.Run();
		}

	}
}
#endif