#if false
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.Implementation.Attributes;

namespace Luau.API {

	/// <summary>
	/// The default implementation of a tester which tests by the presence of the built in attributes.
	/// </summary>
	public sealed class LuauMemberCandidacyByAttribute : LuauMemberCandidacyTester {

		/// <summary>
		/// A shared instance of this tester.
		/// </summary>
		public static LuauMemberCandidacyByAttribute Instance { get; } = new LuauMemberCandidacyByAttribute();


		/// <inheritdoc/>
		public override bool ShouldParseTypesInAssembly(Assembly assembly) {
			return assembly.GetTypes().Any(ShouldUseType);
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
				(shouldUseGetter, shouldUseSetter) = attribute.AutoResolve(property);
				return;
			}
			shouldUseGetter = false;
			shouldUseSetter = false;
		}
	}
}
#endif