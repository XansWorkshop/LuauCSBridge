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
		/// before using this, or use <see cref="Initialize(LuauRequireBehavior, IEnumerable{MemberAccessMarshal}, string)"/>.
		/// </summary>
		/// <param name="globalNamespaceName">The name of the global namespace. C# types are resolved using their full name, 
		/// albeit with the <see langword="global"/> prefix (i.e. <c>global.Luau.API.Types.EventHandle</c>). This string
		/// parameter can be used to customize what that root table is called.</param>
		public static void Initialize(string? globalNamespaceName = null) {
			LuauState.InitializeCSharpInterop(globalNamespaceName);
		}

		/// <summary>
		/// This performs the setup of the C#/Luau bridge, which freezes much of the static properties of <see cref="LuauState"/>.
		/// This must be called before the <see cref="LuauState"/> can be used.
		/// </summary>
		/// <param name="requireBehavior">The object which determines how <see langword="require"/> resolves scripts.</param>
		/// <param name="accessors">Zero or more <see cref="MemberAccessMarshal"/>s which provide and manage access to C# code from Luau.</param>
		/// <param name="globalNamespaceName">The name of the global namespace. C# types are resolved using their full name, 
		/// albeit with the <see langword="global"/> prefix (i.e. <c>global.Luau.API.Types.EventHandle</c>). This string
		/// parameter can be used to customize what that root table is called.</param>
		public static void Initialize(LuauRequireBehavior? requireBehavior, IEnumerable<MemberAccessMarshal> accessors, string? globalNamespaceName = null) {
			LuauState.CustomRequireBehavior = requireBehavior;
			LuauState.MemberAccessMarshals = accessors.ToImmutableArray();
			foreach (MemberAccessMarshal marshal in LuauState.MemberAccessMarshals) {
				foreach (ConstructorInfo ctor in marshal.GetExtendableTypes()) {
					if (ctor is null) throw new InvalidOperationException($"A null constructor was returned by {marshal}'s {nameof(MemberAccessMarshal.GetExtendableTypes)}");
					ExtensionTypeAssemblyGenerator.GenerateExtensionTypeFor(ctor);
				}
			}
			ExtensionTypeAssemblyGenerator.FinishExtensionTypeGeneration();
			LuauState.InitializeCSharpInterop(globalNamespaceName);
		}
	}
}
