using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Luau.API.Types;

namespace Luau.API {

	/// <summary>
	/// Common functions and globals to add to Luau.
	/// </summary>
	public static partial class TableDumper {

		//public static int Require(PLuaState L) {
		//	using LuauState state = new LuauState(L);
		//}

		/// <summary>
		/// Observes and prints the contents of the table at the specified <paramref name="index"/> on the Luau stack. 
		/// References are handled and displayed as paths, so cyclic tables are supported. Returns <see langword="null"/> if 
		/// the object on the stack is not a table.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read the table from.</param>
		/// <param name="index">The index of the table on the stack to print.</param>
		/// <param name="raw">If <see langword="true"/>, table access is raw and looks at the literal table. Otherwise, the <c>__iter</c> metamethod will be used if possible.</param>
		/// <returns></returns>
		public static string? DumpTable(LuauState state, int index, bool raw = true) {
			state.EnterLock();
			try {
				if (!state.IsTable(index)) return null;
				using BufferTextWriter sw = new BufferTextWriter();
				using IndentedTextWriter writer = new IndentedTextWriter(sw, "\t");
				DumpTable(state, index, writer, raw, []);
				return sw.ToString();
			} finally {
				state.ExitLock();
			}
		}

		private static void DumpTable(LuauState state, int index, IndentedTextWriter writer, bool raw, HashSet<size_t> knownTables) {
			state.EnterLock();
			try {
				if (!state.IsTable(index)) return;
				using StrongTableReference handle = state.ToTable(index)!;
				writer.WriteLine(handle);
				writer.Indent++;
				StrongTableReference.TableEnumerator enumerator = handle.GetEnumerator(!raw);
				while (enumerator.MoveNext()) {
					ReadOnlySpan<object?> data = enumerator.Current;
					writer.Write('[');
					writer.Write(data[0]);
					writer.Write(']');
					writer.Write(" = ");
					for (int i = 1; i < data.Length; i++) {
						object? value = data[i];
						if (value is StrongTableReference table) {
							if (!knownTables.Add(table.Address)) {
								writer.WriteLine(table.ToString());
							} else {
								table.PushToStack(state);
								DumpTable(state, -1, writer, raw, knownTables);
								state.Pop();
							}
						} else if (value is StrongFunctionReference function) {
							writer.WriteLine(function.ToString());
						} else if (value is StrongUserdataReference userdata) {
							writer.WriteLine(userdata.ToString());
						} else if (value is string strVal) {
							writer.WriteLine($"\"{strVal.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"");
						} else if (value is null) {
							writer.WriteLine("nil");
						} else {
							writer.WriteLine(value.ToString() ?? string.Empty);
						}

						if (i < data.Length - 1) {
							writer.Write("; ");
						}
					}
				}
				writer.Indent--;
			} finally {
				state.ExitLock();
			}
		}


		/// <summary>
		/// A helper class which implements <see cref="TextWriter"/>. It writes using Unicde and, unlike a traditional
		/// <see cref="StringWriter"/>, will not shit the bed when encountering a \0 NUL (this is caused by the C side
		/// of <see cref="StringBuilder"/> which uses <c>const char*</c>, a null terminated string).
		/// </summary>
		private sealed class BufferTextWriter : TextWriter {
			public override Encoding Encoding { get; } = Encoding.Unicode;
			private readonly MemoryStream _backingStream = new MemoryStream();

			/// <summary>
			/// Unicode supplements for control characters.
			/// </summary>
			private static readonly char[] SUBSTITUTES = [
				'␀', '␁', '␂', '␃', '␄', '␅', '␆', '␇', '␈', '\0', '\0',
				'␋', '␌', '\0', '␎', '␏', '␐', '␑', '␒', '␓', '␔', '␕',
				'␖', '␗', '␘', '␙', '␚', '␛', '␜', '␝', '␞', '␟',
			];

			public override void Write(char value) {
				uint value32 = value;
				if (value32 < SUBSTITUTES.Length) {
					char replacement = SUBSTITUTES[value32];
					if (replacement != '\0') value = replacement;
				} else if (value == '\x7F') {
					value = '␡';
				}
				_backingStream.WriteByte((byte)((value >>> 0) & 0xFF));
				_backingStream.WriteByte((byte)((value >>> 8) & 0xFF));
			}

			public override string ToString() {
				return Encoding.GetString(_backingStream.ToArray());
			}

			protected override void Dispose(bool disposing) {
				base.Dispose(disposing);
				_backingStream.Dispose();
			}

			
		}
	}
}
