using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Linq;

using Godot;

using Luau.Interop.Attributes;
using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// Represents a proper Luau script. This is wrapper around a <see cref="LuauState"/> which manages its execution and invocation.
	/// This also implements additional tracking 
	/// </summary>
	[ExposeToLuau]
	public sealed class LuauScript : IDisposable {

		private readonly LuauState _state;

		/// <summary>
		/// Exposes the underlying state.
		/// </summary>
		public LuauState State => _state;

		/// <summary>
		/// The name of this script, which is usually its file name.
		/// </summary>
		[LuauProperty]
		public string Name => _state.GetThreadData().Name;

		/// <summary>
		/// This event is fired when a new <see cref="LuauScript"/> is created, and can be used to modify the globals
		/// of the script.
		/// </summary>
		public static event ModifyStateDelegate? OnSettingUpGlobals;

		/// <summary>
		/// If <see langword="true"/>, expose a <c>script</c> variable into all <see cref="LuauState"/>s made via this class.
		/// This is done after <see cref="OnSettingUpGlobals"/>, so if anything there tried to add <c>script</c>, this will
		/// override it.
		/// </summary>
		/// <value>
		/// <see langword="true"/>
		/// </value>
		public static bool ExposeScript { get; set; } = true;

		/// <summary>
		/// Create a new <see cref="LuauScript"/> with a name and source code.
		/// </summary>
		/// <param name="name">The name of this source. Used to identify it in logs. This name can be prefixed, see <see cref="LuauState.Load(string, ReadOnlySpan{byte})"/></param>
		/// <param name="sourceCode">The Luau source code to load.</param>
		public LuauScript(string name, string sourceCode) {
			LuauCompliance.NewObjectCallback?.Invoke(this);
			ArgumentException.ThrowIfNullOrWhiteSpace(name);
			_state = new LuauState();
			LuauCustomThreadData data = _state.GetThreadData();
			data.Script = this;

			if (name.StartsWith('@') || name.StartsWith('=')) {
				data.Name = name[1..];
			} else {
				data.Name = name;
			}

			OnSettingUpGlobals?.Invoke(_state);
			if (ExposeScript) {
				_state.PushManaged(this, true);
				_state.SetGlobal("script");
			}
			_state.CompileAndLoad(name, sourceCode.Trim());
		}

		/// <summary>
		/// Create a new <see cref="LuauScript"/> from a file. This sets the script's name to the full path of the file.
		/// </summary>
		/// <param name="resource">The <c>res://</c> path of the Luau file.</param>
		/// <param name="additionalSetup">When not <see langword="null"/>, this is invoked before the globals are sandboxed.</param>
		public LuauScript(string resource) {
			LuauCompliance.NewObjectCallback?.Invoke(this);
			ArgumentException.ThrowIfNullOrWhiteSpace(resource);
			_state = new LuauState();
			LuauCustomThreadData data = _state.GetThreadData();
			data.Script = this;
			data.Name = resource;

			string src = File.ReadAllText(ProjectSettings.GlobalizePath(resource));

			OnSettingUpGlobals?.Invoke(_state);
			if (ExposeScript) {
				_state.PushManaged(this, true);
				_state.SetGlobal("script");
			}
			_state.CompileAndLoad("@" + resource, src);
		}

		~LuauScript() {
			LuauCompliance.DestructorInvokedCallback?.Invoke(this);
			Dispose(false);
		}

		/// <summary>
		/// Executes the contents of this script. This can only be used once!
		/// <para/>
		/// </summary>
		/// <returns></returns>
		public LuauStatus Execute() {
			try {
				return _state.Resume();
			} catch (LuauStatusException exception) {
				GD.PrintErr($"[ERROR] {exception.Message}");
				return exception.Status;
			}
		}

		public void Dispose() {
			GC.SuppressFinalize(this);
			Dispose(true);
		}

		private void Dispose(bool disposing) {
			((IDisposable)_state).Dispose();
		}

		public override string ToString() {
			return $"{nameof(LuauScript)}[Name={Name}]";
		}

		public delegate void ModifyStateDelegate(LuauState state);
	}
}
