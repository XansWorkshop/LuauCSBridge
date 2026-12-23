using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

using Luau.API.Attributes;
using Luau.Implementation.Wrapper.IL.ExtensionTypeSystem;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a type. This could (and often will) be a <see cref="Type"/>, but in some cases, it may also represent
	/// a Luau type declaration created via the :Extend() method on types decorated with <see cref="LuauExtensionTypeAttribute"/>.
	/// <para/>
	/// To create the correct type for an object, use <see cref="GetType(object)"/>
	/// </summary>
	public sealed class TypeWrapper : IEquatable<TypeWrapper>, IEquatable<Type> {

		/// <summary>
		/// If this wrapper represents a real <see cref="Type"/>, this is that type. Otherwise, this is the
		/// base C# <see cref="Type"/> which is decorated with <see cref="LuauExtensionTypeAttribute"/>.
		/// </summary>
		public Type CSharpType { get; }

		/// <summary>
		/// If this stores a Luau extended type, this is the type. Otherwise, this is <see langword="null"/>.
		/// </summary>
		internal ExtensionTypeDeclaration? LuauType { get; }

		/// <summary>
		/// This is <see langword="true"/> if this is a custom Luau extension type, and false if it represents a standard C# type.
		/// </summary>
		[MemberNotNullWhen(true, nameof(LuauType))]
		public bool IsCustomType => LuauType != null;

		/// <summary>
		/// The name of this type. This is either the plain C# <see cref="MemberInfo.Name"/>, or the Luau type's display name
		/// as provided in the constructor.
		/// </summary>
		public string Name => LuauType?.DisplayName ?? CSharpType.Name;

		/// <summary>
		/// The name of this type. This is either the plain C# <see cref="System.Type.FullName"/>, or the string representation
		/// <c>LuauType[Name="{DisplayName}", From={ParentCSharpType.FullName}, Extends={ParentLuauType?.ToString() ?? "N/A"}]</c>
		/// </summary>
		public string FullName => LuauType?.ToString() ?? CSharpType.FullName!;

		/// <summary>
		/// The handle to this type is either its <see cref="RuntimeTypeHandle"/>, or if this is a Luau extension type,
		/// its unique type ID.
		/// </summary>
		internal size_t Handle { get; }

		/// <summary>
		/// Returns the proper <see cref="TypeWrapper"/> for the provided <paramref name="object"/>, which must not be
		/// <see langword="null"/>.
		/// </summary>
		/// <remarks>
		/// Reference equality is not guaranteed, however <c> == </c> has been overridden.
		/// </remarks>
		/// <param name="object">The object to get the type of. If this object belongs to an extension type, this will return the
		/// appropriate kind of <see cref="TypeWrapper"/>.</param>
		/// <returns></returns>
		public static TypeWrapper GetType(object @object) {
			ArgumentNullException.ThrowIfNull(@object);
			if (@object is IGeneratedExtensionType extensionType) {
				return extensionType.Type.TypeWrapper; // We can reuse this

			} else if (@object is Type literal) {
				return new TypeWrapper(literal);

			} else if (@object is RuntimeTypeHandle handle) {
				Type? resolved = Type.GetTypeFromHandle(handle);
				if (resolved == null) throw new InvalidOperationException("Unable to resolve type from handle.");
				return new TypeWrapper(resolved);

			} else {
				return new TypeWrapper(@object.GetType());
			}
		}

		internal TypeWrapper(Type csType) {
			ArgumentNullException.ThrowIfNull(csType);
			if (csType.IsGenericParameter) throw new NotSupportedException("Cannot wrap a generic type or method parameter.");
			if (csType.IsPointer) throw new NotSupportedException("Cannot wrap a pointer type.");
			CSharpType = csType;
			LuauType = null;
			Handle = (size_t)CSharpType.TypeHandle.Value;
		}

		/// <summary>
		/// To be used by <see cref="ExtensionTypeDeclaration"/>'s constructor only!
		/// </summary>
		/// <param name="csType"></param>
		/// <param name="luauType"></param>
		internal TypeWrapper(Type csType, ExtensionTypeDeclaration luauType) {
			ArgumentNullException.ThrowIfNull(luauType);
			CSharpType = csType;
			LuauType = luauType;
			Handle = (size_t)luauType.RefNumber;
		}

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="TypeWrapper"/> represents a type that is assignable to the provided <paramref name="type"/>,
		/// meaning this is either equal to, or a child class of, the provided <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The type that may or may not be a base type of this, or equal to this.</param>
		/// <returns></returns>
		public bool IsAssignableTo(Type type) {
			return CSharpType.IsAssignableTo(type);
		}

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="TypeWrapper"/> represents a type that is assignable to the provided <paramref name="type"/>,
		/// meaning this is either equal to, or a child class of, the provided <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The type that may or may not be a base type of this, or equal to this.</param>
		/// <returns></returns>
		internal bool IsAssignableTo(ExtensionTypeDeclaration type) {
			if (LuauType != null) {
				return LuauType.IsAssignableTo(type);
			}
			return false;
		}

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="TypeWrapper"/> represents a type that is assignable to the provided <paramref name="type"/>,
		/// meaning this is either equal to, or a child class of, the provided <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The type that may or may not be a base type of this, or equal to this.</param>
		/// <returns></returns>
		public bool IsAssignableTo(TypeWrapper type) {
			if (LuauType != null) {
				if (type.LuauType != null) {
					return LuauType.IsAssignableTo(type.LuauType);
				} else {
					return LuauType.IsAssignableTo(type.CSharpType);
				}
			} else {
				return type.LuauType == null && CSharpType.IsAssignableTo(type.CSharpType);
			}
		}

		/// <inheritdoc/>
		public override string ToString() => FullName;

		/// <inheritdoc/>
		public bool Equals(Type? other) {
			if (other is null) return false;
			return CSharpType == other;
		}

		/// <inheritdoc/>
		public bool Equals(TypeWrapper? other) {
			if (other is null) return false;
			if (ReferenceEquals(this, other)) return true;
			if (CSharpType != other.CSharpType) return false;
			if (LuauType != other.LuauType) return false;
			return true;
		}

		/// <inheritdoc/>
		public override bool Equals(object? obj) {
			if (obj is Type type) return Equals(type);
			if (obj is TypeWrapper wrapper) return Equals(wrapper);
			return false;
		}

		/// <inheritdoc/>
		public override int GetHashCode() {
			return (CSharpType?.GetHashCode() ?? LuauType!.GetHashCode()) ^ 0x69420;
		}

		/// <inheritdoc/>
		public static bool operator ==(TypeWrapper? left, TypeWrapper? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <inheritdoc/>
		public static bool operator !=(TypeWrapper? left, TypeWrapper? right) => !(left == right);

		/// <summary>
		/// Implicitly reads <see cref="CSharpType"/> and returns it.
		/// </summary>
		/// <param name="wrapper"></param>
		[return: NotNullIfNotNull(nameof(wrapper))]
		public static implicit operator Type?(TypeWrapper? wrapper) => wrapper?.CSharpType;
	}
}
