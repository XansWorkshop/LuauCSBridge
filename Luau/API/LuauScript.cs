using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Formats.Tar;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Compiler;
using Luau.API.Types;
using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// <strong>NOTICE: You <em>must</em> use <see cref="LuauCSBridgeLoader.Initialize(string)"/> (or a variation thereof) before this class is usable!</strong>
	/// <para/>
	/// Most programs should be loaded through this class. This is a wrapper around a <see cref="LuauState"/> which provides a useful representation of
	/// a running Luau program to both the C# application and to the Luau script itself.
	/// <para/>
	/// When a program is loaded from this class, by default, a <c>script</c> variable is made available to the running Luau code.
	/// </summary>
	[ExposeToLuau]
	public class LuauScript : IDisposable {

		/// <summary>
		/// This is the backing field for <see cref="State"/>.
		/// </summary>
		protected readonly LuauState state;

		/// <summary>
		/// Exposes the underlying state.
		/// </summary>
		public LuauState State => state;

		/// <summary>
		/// Returns <see langword="true"/> if the underlying state of this script has not been closed
		/// via disposal.
		/// </summary>
		[ExposeToLuau]
		public bool IsLive => State.IsLive;

		/// <summary>
		/// The name of this script, which is usually its file name.
		/// </summary>
		[ExposeToLuau]
		public virtual string Name => state.GetThreadData()!.Name;

		/// <summary>
		/// The path to this script, if it is reprented by a file or other resource. This is used by the default
		/// <c>require</c> implementation when possible.
		/// </summary>
		[ExposeToLuau]
		public virtual string? Path { get; }

		/// <summary>
		/// Create a new <see cref="LuauScript"/> from a file.
		/// </summary>
		/// <param name="file">The file containing the source code.</param>
		/// <param name="options">Optional parameters which configure how the compiler works. Not generally recommended; the defaults are sufficient for basically everything.</param>
		public LuauScript(FileInfo file, CompilerOptions? options = null) : this("@" + file.Name, File.ReadAllText(file.FullName), options) {
			Path = file.FullName;
		}

		/// <summary>
		/// Create a new <see cref="LuauScript"/> with a name and source code.
		/// </summary>
		/// <param name="name">The name of this source. Used to identify it in logs. This name can be prefixed, see <see cref="LuauState.Load(string, ReadOnlySpan{byte})"/></param>
		/// <param name="sourceCode">The Luau source code to load.</param>
		/// <param name="options">Optional parameters which configure how the compiler works. Not generally recommended; the defaults are sufficient for basically everything.</param>
		public LuauScript(string name, string sourceCode, CompilerOptions? options = null) {
			ArgumentException.ThrowIfNullOrWhiteSpace(name);
			state = new LuauState();
			LuauCustomThreadData data = state.GetThreadData()!;
			data.Script = this;

			if (name.StartsWith('@') || name.StartsWith('=')) {
				data.Name = name[1..];
			} else {
				data.Name = name;
			}

			SetupGlobals();
			state.CompileAndLoad(name, sourceCode.Trim(), options);
		}

		/// <summary>
		/// Wrap the provided <paramref name="existing"/> state in a script of this type.
		/// This sets its <see cref="LuauCustomThreadData.Script"/> property and calls
		/// <see cref="SetupGlobals"/>.
		/// </summary>
		/// <param name="existing">The existing <see cref="LuauState"/> to associate with.</param>
		/// <param name="path">Sets <see cref="Path"/>, and is used for <see cref="Name"/>.</param>
		public LuauScript(LuauState existing, string? path) {
			ArgumentNullException.ThrowIfNull(existing);
			LuauCustomThreadData? data = existing.GetThreadData();
			if (data == null) throw new NotSupportedException("Cannot create a script around a coroutine.");

			string name = "<no name>";
			name = System.IO.Path.GetFileName(path) ?? name;

			state = existing;
			data.Script = this;
			data.Name = name;
			SetupGlobals();
		}

		/// <summary>
		/// This constructor is intended for inherited types which want their own construction behavior.
		/// This sets up only <see cref="state"/> and sets <see cref="LuauCustomThreadData.Script"/>.
		/// <para/>
		/// Vitally, this does not compile/load any code, nor does this call <see cref="SetupGlobals"/>.
		/// </summary>
		protected LuauScript() {
			state = new LuauState();
			LuauCustomThreadData data = state.GetThreadData()!;
			data.Script = this;
		}

		/// <nodoc/>
		~LuauScript() {
			Dispose(false);
		}

		/// <summary>
		/// Sets up the custom global variables added by this script instance. It is called by the constructor
		/// before compiling and loading the script contents.
		/// </summary>
		protected virtual void SetupGlobals() {
			state.Push(this);
			state.SetGlobal("script");
		}

		/// <summary>
		/// When called by Lua, this returns the <see cref="LuauScript"/> that is actively running the caller.
		/// </summary>
		/// <returns></returns>
		[ExposeToLuau]
		public static LuauScript? GetExecutingScript() {
			LuauState? current = LuauState.Current;
			if (current == null) return null;
			LuauCustomThreadData data = current.GetThreadData()!;
			return data.Script;
		}

		/// <summary>
		/// Executes the contents of this script. This can only be used once!
		/// </summary>
		/// <exception cref="LuauStatusException">Something goes wrong during execution.</exception>
		/// <returns></returns>
		public virtual LuauStatus Run() {
			return state.Resume();
		}

		/// <summary>
		/// Destroy this script and free its state.
		/// </summary>
		public void Dispose() {
			GC.SuppressFinalize(this);
			Dispose(true);
		}

		/// <summary>
		/// The implementation which disposes of this object.
		/// </summary>
		/// <param name="disposing"></param>
		protected virtual void Dispose(bool disposing) {
			((IDisposable)state).Dispose();
		}

		/// <inheritdoc/>
		public override string ToString() {
			return $"{GetType().Name}[Name={Name}]";
		}
	}
}
