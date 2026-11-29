using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Luau.API.Compiler;
using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// This class represents the actual functionality behind <c>require()</c>. By implementing this type and providing it to the 
	/// <see cref="LuauCSBridgeLoader"/>, API providers can precisely control when, where, and how <c>require()</c> works in user scripts, if it works
	/// at all.
	/// </summary>
	/// <remarks>
	/// This library is a very minimal wrapper around Luau. Notably, it does not include the <c>Luau.Require</c> module which implements the native
	/// functionality of <c>require()</c>, so this class serves as a supplement for an artificial alternative.
	/// </remarks>
	public abstract class LuauRequireBehavior {

		/// <summary>
		/// Called immediately after the cache lookup returns <see cref="CacheType.NotCached"/>. This method should provide the source 
		/// code to compile, as well as a program name, representing the script being required based on the values present in the Luau 
		/// stack of <paramref name="requiringState"/> (typically a single string value).
		/// <para/>
		/// This should never load from the cache. You had your opportunity to do this in <see cref="TryGetCached(LuauState)"/>.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <param name="sourceCodeOrError">The resulting source code of the program, if loading was successful. Otherwise, an error message.</param>
		/// <param name="programName">The name of the program, used in debug logs. This can have prefixes; see <see cref="LuauState.Load(string, ReadOnlySpan{byte})"/>.</param>
		/// <param name="compilerOptions">Explicitly defined compiler options to override the defaults.</param>
		/// <returns></returns>
		public abstract bool TryGetSource(LuauState requiringState, out string sourceCodeOrError, [NotNullWhen(true)] out string? programName, out CompilerOptions? compilerOptions);

		/// <summary>
		/// The first method that is called when <c>require()</c> is invoked. This is intended to try to find an existing instance 
		/// of the result of requiring the module described by whatever values are on the stack of the <paramref name="requiringState"/> 
		/// (typically a single string value).
		/// <para/>
		/// If an instance exists, its reference will be pushed to the stack, and this will return <see cref="CacheType.Present"/>.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <returns></returns>
		public abstract CacheType TryGetCached(LuauState requiringState);

		/// <summary>
		/// This method is called twice. Once the program is compiled, this is called for the first time with <paramref name="isPreCache"/> = <see langword="true"/>.
		/// In this scenario, the implementor is expected to mark the loaded script/state as <see cref="CacheType.BeingRequired"/>. It should not yet be cached.
		/// <para/>
		/// On the second call, the script has finished execution, and <paramref name="isPreCache"/> = <see langword="false"/>. Its <see cref="CacheType"/> should 
		/// be set to <see cref="CacheType.Present"/>, because at this point the script is known to be good and has returned its value. It should also be stored in
		/// the cache at this point, obviously.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <param name="loadedScript">The <see cref="LuauScript"/> that was created from the resolved code found by <c>require()</c>, if a script was actually created. This reference must be held, otherwise it may unload the code.</param>
		/// <param name="loadedState">The <see cref="LuauState"/> that was created from the resolved code found by <c>require()</c>. If the <paramref name="loadedScript"/> is defined, this must be <see langword="null"/> or equal to its state.</param>
		/// <param name="isPreCache">If <see langword="true"/>, this is an early cache set which sets the script before it's actually done running, used to detect cyclic requires.</param>
		public abstract void SetCached(LuauState requiringState, LuauScript? loadedScript, LuauState? loadedState, bool isPreCache);

		/// <summary>
		/// Once <see cref="TryGetSource(LuauState, out string, out string?, out CompilerOptions?)"/> has been called and immediately <em>before</em> the 
		/// program is compiled, this is invoked, and can be used to assign a <see cref="LuauScript"/> to the newly created <paramref name="requiredState"/>.
		/// <para/>
		/// This step is optional, but in general it is recommended as scripts allow injecting globals and other useful things into a script that are not
		/// necessarily universal.
		/// </summary>
		/// <param name="requiringState">The state that called require()</param>
		/// <param name="requiredState">The state that was just created with the code that was in the loaded script from <c>require()</c></param>
		/// <returns></returns>
		public abstract LuauScript? CreateScriptFrom(LuauState requiringState, LuauState requiredState);

		/// <summary>
		/// The manner in which a state is cached.
		/// </summary>
		public enum CacheType {

			/// <summary>
			/// No value is cached right now.
			/// </summary>
			NotCached,

			/// <summary>
			/// A value is about to be cached; it is in the process of being required. Typically indicates a cyclic require.
			/// </summary>
			BeingRequired,

			/// <summary>
			/// A value has been cached and can be returned.
			/// </summary>
			Present

		}

	}
}
