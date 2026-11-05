using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;


namespace Luau.Native {

	/// <summary>
	/// A helper class which destroys the <see cref="ILGenerator"/> within <see cref="DynamicMethod"/>s to free up some small amount of memory.
	/// </summary>
	internal static class DynamicMethodCleaner {
		private static FieldInfo? fld;

		/// <summary>
		/// Destroys the <see cref="ILGenerator"/> from a <see cref="DynamicMethod"/>. This saves a small amount of memory in particularly large programs
		/// (about 200MB with just Godot).
		/// </summary>
		/// <param name="dynMethod"></param>
		internal static void DestroyILGenerator(DynamicMethod dynMethod) {
			fld ??= typeof(DynamicMethod).GetField("_ilGenerator", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy)!;
			fld.SetValue(dynMethod, null);
		}

	}
}
