using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API {

	/// <summary>
	/// The compliance API is required to ensure that Luau gets used properly in <em>The Conservatory</em>, the game this library was made for.
	/// You can use this too, if you really want to, but most programmers aren't so stingy about such perfection.
	/// </summary>
	public static class LuauCompliance {

		/// <summary>
		/// A reference to the new-object callback. See <see cref="SetNewObjectCallback(Action{object})"/>.
		/// </summary>
		internal static Action<object>? NewObjectCallback { get; private set; }
		
		/// <summary>
		/// A reference to the destructor invocation callback. See <see cref="SetDestructorCallback(Action{object})"/>
		/// </summary>
		internal static Action<object>? DestructorInvokedCallback { get; private set; }

		/// <summary>
		/// Designed primarily for <em>The Conservatory</em>. When set, this callback is invoked upon the creation of a new
		/// <see cref="LuauState"/> or <see cref="LuauScript"/>.
		/// <para/>
		/// In <em>The Conservatory</em>, this system is used to inform its GC tracker of a new object. This works in tandem with 
		/// <see cref="SetDestructorCallback"/>; if one of these two object types are garbage collected, it is considered to
		/// be a fatal mistake on the part of the programmer, and thus it will crash the game immediately.
		/// </summary>
		/// <param name="newStateCallback">A callback that is invoked when a new <see cref="LuauState"/> is created.</param>
		public static void SetNewObjectCallback(Action<object> newStateCallback) {
			if (NewObjectCallback != null) throw new InvalidOperationException("The new object callback has already been set.");
			NewObjectCallback = newStateCallback;
		}

		/// <summary>
		/// Designed primarily for <em>The Conservatory</em>. When set, this callback is invoked in the destructor (finalizer)
		/// of <see cref="LuauState"/> and <see cref="LuauScript"/>.
		/// <para/>
		/// In <em>The Conservatory</em>, this system is used to inform its GC tracker of a collection. This works in tandem with 
		/// <see cref="SetNewObjectCallback"/>; if one of these two object types are garbage collected, it is considered to
		/// be a fatal mistake on the part of the programmer, and thus it will crash the game immediately.
		/// </summary>
		/// <param name="dtorInvokedCallback">A callback that is invoked when a <see cref="LuauState"/>'s destructor runs.</param>
		public static void SetDestructorCallback(Action<object> dtorInvokedCallback) {
			if (DestructorInvokedCallback != null) throw new InvalidOperationException("The destructor invocation callback has already been set.");
			DestructorInvokedCallback = dtorInvokedCallback;
		}
	}
}
