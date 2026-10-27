using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Text;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// Used to add certain <see cref="System.Numerics"/> members into Luau. This is intended for use by 
	/// <em>Godot: Conservatory Edition</em> which replaces the Godot vector/transform structs with those
	/// from <see cref="System.Numerics"/> for hardware acceleration.
	/// </summary>
	public sealed class LuauMemberCandidacyNumerics : LuauMemberCandidacyTester {

		/// <summary>
		/// At least, supported in Godot: Conservatory Edition...
		/// </summary>
		private static readonly FrozenSet<Type> GODOT_SUPPORTED_NUMERICS = [
			typeof(Vector2),
			typeof(Vector3),
			typeof(Vector4),
			typeof(Quaternion),
			typeof(Plane),
			typeof(Matrix3x2),
			typeof(Matrix4x4)
		];

		/// <inheritdoc/>
		public override bool ShouldParseTypesInAssembly(Assembly assembly) {
			return assembly == typeof(Vector4).Assembly;
		}

		/// <inheritdoc/>
		public override bool ShouldUseType(Type type) {
			return GODOT_SUPPORTED_NUMERICS.Contains(type);
		}

		/// <inheritdoc/>
		public override bool ShouldUseConstructor(ConstructorInfo ctor) {
			throw new NotImplementedException();
		}

		/// <inheritdoc/>
		public override bool ShouldUseMethod(MethodInfo method) {
			throw new NotImplementedException();
		}

		/// <inheritdoc/>
		public override void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter) {
			throw new NotImplementedException();
		}
	}
}
