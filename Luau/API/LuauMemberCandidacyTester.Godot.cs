using System;
using System.Collections.Generic;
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
			return type.IsAssignableTo(typeof(GodotObject)) || type == typeof(StringName);
		}

		/// <inheritdoc/>
		public override bool ShouldUseConstructor(ConstructorInfo ctor) {
			return ctor.IsPublic && ctor.GetParameters().Length == 0;
		}

		/// <inheritdoc/>
		public override bool ShouldUseMethod(MethodInfo method) {
			if (!method.IsPublic) return false;
			if (!LuauCompliance.IsValidMethod(method, false)) return false;
			if (method.DeclaringType == null) return false;

			Type? methodName = method.DeclaringType.GetNestedType("MethodName");
			if (methodName == null) return false;

			FieldInfo? containerField = methodName.GetField(method.Name);
			if (containerField == null) return false;

			StringName? realName = containerField.GetValue(null) as StringName;

			return realName != null; // This only exposes Godot methods.
		}

		/// <inheritdoc/>
		public override void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter) {
			// Never use properties in Godot.
			// In GodotSharp, properties are generated from the pre-existing godot Get/Set methods which have the exact naming scheme
			// as the Luau generated properties. This causes a collision where the same method collides with itself.
			shouldUseGetter = false;
			shouldUseSetter = false;
			/*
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

			shouldUseGetter = getter != null && getter.IsPublic && MethodCallAdapter.IsValidMethod(getter);
			shouldUseSetter = setter != null && setter.IsPublic && MethodCallAdapter.IsValidMethod(setter);
			*/
		}
	}
}
