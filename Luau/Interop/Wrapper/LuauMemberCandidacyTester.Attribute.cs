using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

using Godot;

using Luau.Interop.Attributes;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// The default implementation of a tester which tests by the presence of the built in attributes.
	/// </summary>
	public sealed class LuauMemberCandidacyByAttribute : LuauMemberCandidacyTester {

		/// <inheritdoc/>
		public override bool ShouldParseTypesInAssembly(Assembly assembly) {
			return assembly != typeof(GodotObject).Assembly;
		}

		/// <inheritdoc/>
		public override bool ShouldUseType(Type type) {
			return type.GetCustomAttribute<ExposeToLuauAttribute>() != null;
		}

		/// <inheritdoc/>
		public override bool ShouldUseConstructor(ConstructorInfo ctor) {
			return ctor.GetCustomAttribute<LuauConstructorAttribute>() != null;
		}

		/// <inheritdoc/>
		public override bool ShouldUseMethod(MethodInfo method) {
			return method.GetCustomAttribute<LuauMethodAttribute>() != null;
		}

		/// <inheritdoc/>
		public override void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter) {
			if (property.GetCustomAttribute<LuauPropertyAttribute>() is LuauPropertyAttribute attribute) {
				shouldUseGetter = property.GetMethod != null && attribute.AllowGet;
				shouldUseSetter = property.SetMethod != null && attribute.AllowSet;
				return;
			}
			shouldUseGetter = false;
			shouldUseSetter = false;
		}
	}
}
