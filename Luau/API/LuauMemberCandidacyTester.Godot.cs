#if false
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Text;

using Godot;

using Luau.Interop.Wrapper;

namespace Luau.API {

	/// <summary>
	/// Specifically for Godot types.
	/// </summary>
	public sealed class LuauMemberCandidacyGodot : LuauMemberCandidacyTester {

		/// <inheritdoc/>
		public override bool ShouldParseTypesInAssembly(Assembly assembly) {
			return assembly == typeof(GodotObject).Assembly;
		}

		/// <inheritdoc/>
		public override bool ShouldUseType(Type type) {
			if (type.IsPublic && !type.IsNestedPublic) {
				return type.IsAssignableTo(typeof(GodotObject)) || type == typeof(StringName) || type.IsEnum || type.IsValueType;
			}
			return false;
		}

		/// <inheritdoc/>
		public override bool ShouldUseConstructor(ConstructorInfo ctor) {
			return ctor.IsPublic && ctor.GetParameters().Length == 0;
		}

		/// <inheritdoc/>
		public override bool ShouldUseMethod(MethodInfo method) {
			if (!method.IsPublic) return false;
			if (method.DeclaringType == null) return false;
			if (method.Name[0] == '_') return false; // Godot uses this for user-overridable implementations, which have public counterparts for general use.

			Type? methodName = method.DeclaringType.GetNestedType("MethodName");
			if (methodName == null) return false;

			// Check for hiding. Godot hides its Get/Set implementations which backs its automatically generated properties.
			EditorBrowsableAttribute? attr = method.GetCustomAttribute<EditorBrowsableAttribute>();
			if (attr != null && attr.State == EditorBrowsableState.Never) return false;

			FieldInfo? containerField = methodName.GetField(method.Name);
			if (containerField == null) return false;

			StringName? realName = containerField.GetValue(null) as StringName;

			return realName != null; // This only exposes Godot methods.
		}

		/// <inheritdoc/>
		public override void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter) {
			MethodInfo? getter = property.GetMethod;
			MethodInfo? setter = property.SetMethod;

			shouldUseGetter = false;
			shouldUseSetter = false;
			if (property.DeclaringType == null) return;

			Type? propertyName = property.DeclaringType!.GetNestedType("PropertyName");
			if (propertyName == null) return;

			FieldInfo? containerField = propertyName.GetField(property.Name);
			if (containerField == null) return;

			StringName? realName = containerField.GetValue(null) as StringName;
			if (realName == null) return;

			shouldUseGetter = getter != null && getter.IsPublic && LuauCompliance.IsValidMethod(getter, false);
			shouldUseSetter = setter != null && setter.IsPublic && LuauCompliance.IsValidMethod(setter, false);
		}
	}
}
#endif