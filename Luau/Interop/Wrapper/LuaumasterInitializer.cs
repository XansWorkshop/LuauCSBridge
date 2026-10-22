using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.Native;

namespace Luau.Interop.Wrapper {
	public static class LuauMasterInitializer {

		/// <summary>
		/// The master function which loads all C# types and generates the interface methods used to adapt
		/// Luau function calls in to C# method calls. This must be called before any Luau is used.
		/// </summary>
		public static unsafe void Initialize() {
			NativeBindings.xan_setOutputHandler(&OutputStreamAppend);
			LuauMemberCandidacyTester[] testers = [
				new LuauMemberCandidacyByAttribute(),
				new LuauMemberCandidacyGodot()
			];

			LuauTypeToIDBinding.InitializeReferencedTypes([typeof(LuauMasterInitializer).Assembly, typeof(GodotObject).Assembly], testers);
			MethodCallAdapter.InitializeAdapters(testers);
		}

		[UnmanagedCallersOnly]
		private static unsafe void OutputStreamAppend(void* L, byte* text, nuint length) {
			LuauState state = new LuauState(L);
			LuauCustomThreadData data = state.GetThreadData();

			if (text == null) {
				if (length == nuint.MaxValue) {
					state.Where(1); // ?
					string top = state.ToString(-1)!;
					state.Pop();

					GD.Print($"[INFO] {top}" + data.PrintBuffer.ToString().Trim());
					data.PrintBuffer.Clear();
				}
			} else {
				string content = Encoding.UTF8.GetString(text, checked((int)length));
				data.PrintBuffer.Append(content);
			}
		}
	}
}
