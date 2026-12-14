using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.API.Access;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.IL.ExtensionTypeSystem;
using Luau.Native;

namespace Luau {

	/// <summary>
	/// This class handles the initialization sequence for the Luau/C# Bridge.
	/// </summary>
	public static class LuauCSBridgeLoader {

		/// <summary>
		/// This performs the setup of the C#/Luau bridge, which freezes much of the static properties of <see cref="LuauState"/>.
		/// This must be called before the <see cref="LuauState"/> can be used.
		/// <para/>
		/// You should set <see cref="LuauState.CustomRequireBehavior"/> and/or <see cref="LuauState.MemberAccessMarshals"/>
		/// before using this, or use <see cref="Initialize(LuauRequireBehavior, IEnumerable{MemberAccessMarshal})"/>.
		/// </summary>
		public static void Initialize() {
			LuauState.InitializeCSharpInterop();
		}

		/// <summary>
		/// This performs the setup of the C#/Luau bridge, which freezes much of the static properties of <see cref="LuauState"/>.
		/// This must be called before the <see cref="LuauState"/> can be used.
		/// </summary>
		/// <param name="requireBehavior"></param>
		/// <param name="accessors"></param>
		public static void Initialize(LuauRequireBehavior? requireBehavior, IEnumerable<MemberAccessMarshal> accessors) {
			LuauState.CustomRequireBehavior = requireBehavior;
			LuauState.MemberAccessMarshals = accessors.ToImmutableArray();
			foreach (MemberAccessMarshal marshal in LuauState.MemberAccessMarshals) {
				foreach (ConstructorInfo ctor in marshal.GetExtendableTypes()) {
					if (ctor is null) throw new InvalidOperationException($"A null constructor was returned by {marshal}'s {nameof(MemberAccessMarshal.GetExtendableTypes)}");
					ExtensionTypeAssemblyGenerator.GenerateExtensionTypeFor(ctor);
				}
			}
			ExtensionTypeAssemblyGenerator.FinishExtensionTypeGeneration();
			LuauState.InitializeCSharpInterop();
		}
	}
}
