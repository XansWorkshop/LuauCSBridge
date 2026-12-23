using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using System.Runtime.Intrinsics;
using System.Text;

using Luau.API.Attributes;
using Luau.API.Compiler;
using Luau.API.Types;
using Luau.Implementation.Metatable;
using Luau.Native;

namespace Luau.API.Access {

	/// <summary>
	/// This type is responsible for managing and controlling access to C# members/types from Luau. All attempts to access the members of a type must
	/// go through the instance(s) of this class that were passed to the <see cref="LuauCSBridgeLoader"/>.
	/// <para/>
	/// Multiple instances of this type can be included in the initializer. They are queried in order, and so long as at least one of them indicates
	/// that a member is accessible, then that member will be accessible.
	/// </summary>
	public abstract partial class MemberAccessMarshal {

		/// <summary>
		/// This <see cref="MemberAccessMarshal"/> is always implemented no matter what, and it is always first. It is what exposes the built
		/// in types (like <see cref="EventHandle"/>) to the system.
		/// </summary>
		public static readonly MemberAccessMarshal INTERNAL_MARSHAL = new ByAttribute([typeof(MemberAccessMarshal).Assembly], true);

		internal readonly TypeFileGenerator _typeFileGenerator = new TypeFileGenerator();

		/// <summary>
		/// An optional method which allows declaring additional universal members, which are the methods like <c>IsA</c>
		/// and <c>CastTo</c> that are available on all C# objects.
		/// <para/>
		/// This method accepts the <see cref="LuauState"/> running, and the key index (or, the name of the member).
		/// When an acceptable key is found, this should push zero or more values onto the Luau stack and then return the number
		/// of values that got pushed.
		/// <para/>
		/// If the key is not usable, this should return <c>-1</c> to indicate it was not applicable. It is possible to check if the
		/// value on the stack is static by using <see cref="LuauState.TryToObject{T}"/>. If the returned object is a <see cref="Type"/>,
		/// it's static.
		/// </summary>
		/// <remarks>
		/// Implementors: See <see cref="GetUniversalMembers"/>
		/// </remarks>
		/// <param name="state">The <see cref="LuauState"/> that is currently running.</param>
		/// <param name="key">The name of the member to get.</param>
		/// <returns></returns>
		protected internal virtual int OnGettingUniversalMembers(LuauState state, string key) => -1;

		/// <summary>
		/// The companion method to <see cref="OnGettingUniversalMembers(LuauState, string)"/>, this method returns the list of supported universal members.
		/// </summary>
		/// <returns></returns>
		protected internal virtual ImmutableArray<string> GetUniversalMembers() => [];

		/// <summary>
		/// Can be used to determine if the provided <paramref name="type"/> provides any members at all. This filters out
		/// which types will invoke other methods in this marshal. If this returns false, the type is considered locked, and
		/// no metamethods work on it.
		/// </summary>
		/// <param name="type">The type being checked.</param>
		public abstract bool IsTypeAllowed(Type type);

		/// <summary>
		/// Provided with a <see cref="Type.FullName"/>, this is responsible for returning that <see cref="Type"/> from the <see cref="Assembly"/> instance(s)
		/// this <see cref="MemberAccessMarshal"/> covers. If no type is applicable, this returns <see langword="null"/>
		/// <para/>
		/// This method is used by the custom <c>require()</c> implementation when searching by namespace. The name may be any string value as it
		/// is unfiltered by the time this method is called.
		/// </summary>
		/// <param name="name">The string argument provided to <c>require</c>.</param>
		/// <returns></returns>
		public abstract Type? GetTypeByName(string name);

		/// <summary>
		/// Returns every <see cref="Type"/> that this marshal exposes, which is used to build the type hierarchy.
		/// </summary>
		/// <returns></returns>
		public abstract ImmutableArray<Type> GetExposedTypes();

		/// <summary>
		/// Used for exporting type information to intellisense of external programs.
		/// <para/>
		/// This class is expected to provide a string for each exposed member. The string should be a field
		/// in a structural type according to Luau's <see href="https://luau.org/types/#structural-type-system">type format</see>.
		/// <para/>
		/// For example:<br/>
		/// <c>yield return $"{nameof(MyMethod)}: &lt;T&gt;(self: {type.Name}, value: T, otherValue: integer) -> boolean")</c><br/>
		/// <c>yield return $"{nameof(MyProperty)}: integer")</c>
		/// </summary>
		/// <param name="type">The type being queried.</param>
		/// <param name="indexer">The indexer that is exposed, if there is one.</param>
		/// <returns></returns>
		public abstract IEnumerable<(MemberInfo member, string? nameOverride)> ExportMembersForTypeDump(Type type, out PropertyInfo? indexer);

		/// <summary>
		/// Invoked as part of Luau's <c>__call</c> metamethod. In Luau, custom classes are represented as tables (think
		/// dictionaries). The <c>__call</c> metamethod is invoked when you try to invoke the table as if it were a function:
		/// <c>myTable()</c>. In the Luau-C# Bridge, this is used for constructors, to mimic the C syntax of stack construction:
		/// <c>MyType instance = MyType()</c>, and thus, this is used by the system to get ahold of the constructor to invoke.
		/// <para/>
		/// This should generally return a <see cref="ConstructorInfo"/>, but where desired, it may also return a <see cref="MethodInfo"/>
		/// if some special method should be used to "construct" the type instead. In general, such a static method should only ever
		/// be used if there is special handling explicitly for Luau only.
		/// </summary>
		/// <param name="declaringType">The type that is being called.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MethodBase? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason);

		/// <summary>
		/// Used by <see cref="LuauState.TryToObject{T}"/> when there is no known conversion from one type into another, just before it returns
		/// a failure result. Typically this is useful for implicit casts from Luau primitives into more complex custom types, but can also be
		/// used to intercept objects of the wrong type for the purposes of implicit casts.
		/// <para/>
		/// This is skipped if the type being read is <see cref="object"/>.
		/// <para/>
		/// Returns true if this <see cref="MemberAccessMarshal"/> handled the type and returned a <paramref name="value"/>.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="state">The <see cref="LuauState"/> being read from.</param>
		/// <param name="index">The index of the object on the Luau stack to read.</param>
		/// <param name="value">The value that was read.</param>
		/// <returns></returns>
		public abstract bool TryCustomConvertLuauValue<T>(LuauState state, int index, out T? value);

		/// <summary>
		/// Used by <see cref="LuauState.TryToObject"/> when there is no known conversion from one type into another, just before it returns
		/// a failure result. Typically this is useful for implicit casts from Luau primitives into more complex custom types, but can also be
		/// used to intercept objects of the wrong type for the purposes of implicit casts.
		/// <para/>
		/// This is skipped if the type being read is <see cref="object"/>.
		/// <para/>
		/// Returns true if this <see cref="MemberAccessMarshal"/> handled the type and returned a <paramref name="value"/>.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> being read from.</param>
		/// <param name="type">The type that the user wants to read as.</param>
		/// <param name="index">The index of the object on the Luau stack to read.</param>
		/// <param name="value">The value that was read.</param>
		/// <returns></returns>
		public abstract bool TryCustomConvertLuauValue(LuauState state, Type type, int index, out object? value);

		/// <summary>
		/// Invoked as part of Luau's <c>__index</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__index</c> metamethod is invoked when reading a key from a table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. Note that because there
		/// is no proper class structure in Lua, there is no way to know if this is for a method call, or to read the literal value,
		/// and as such it is up to the implementor to determine which <see cref="MemberInfo"/> to return based solely on the given
		/// <paramref name="name"/> as requested by Luau.
		/// <para/>
		/// This may return a <see cref="MethodInfo"/> (which will be returned verbatim), a <see cref="PropertyInfo"/> 
		/// or a <see cref="FieldInfo"/> (which will have its value read). It can also return an <see cref="EventInfo"/>, 
		/// which will automatically be wrapped into a <see cref="EventHandle"/>.
		/// <para/>
		/// <strong>Enum Type Warning:</strong> Enums <strong>do not call this method</strong> and always expose every field.
		/// </summary>
		/// <remarks>
		/// <strong>Method Overloads:</strong> Due to how Lua works, method overloads are not easily possible. This is because at
		/// this point in the program, Lua is asking the class for what member exists with a given name. That's why you have to
		/// return the member. There is no context as to a function call or any arguments at this point in time.
		/// </remarks>
		/// <param name="declaringType">The type that is being indexed.</param>
		/// <param name="name">The name of the member being indexed.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberGet(Type declaringType, string name, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of Luau's <c>__newindex</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__newindex</c> metamethod is invoked when writing a key to the table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. As part of Lua's semantics,
		/// assignments cannot be method calls, so this should ideally return a <see cref="PropertyInfo"/> or a <see cref="FieldInfo"/>.
		/// <para/>
		/// This may return a <see cref="PropertyInfo"/> or a <see cref="FieldInfo"/> (which will have its value written to).
		/// <see cref="EventInfo"/> returns are not valid in setters, nor are <see cref="MethodInfo"/>.
		/// </summary>
		/// <remarks>
		/// <strong>Method Overloads:</strong> Due to how Lua works, method overloads are not easily possible. This is because at
		/// this point in the program, Lua is asking the class for what member exists with a given name. That's why you have to
		/// return the member. There is no context as to a function call or any arguments at this point in time.
		/// </remarks>
		/// <param name="declaringType">The type that is being written to.</param>
		/// <param name="name">The name of the member being assigned to.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberSet(Type declaringType, string name, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of both Luau's <c>__index</c> method, this is used when reading from a C# type with a number or integer.
		/// String keys go to <see cref="OnMemberGet(Type, string, out RejectionReason)"/>.
		/// <para/>
		/// Note that this is intended for array-like access, so the Luau value is adjusted appropriately such that [1] in Luau is passed to C# as [0] (as
		/// these refer to the same position in the array between the two languages).
		/// </summary>
		/// <param name="declaringType">The type that is being read from or written to.</param>
		/// <param name="indexType">The type of the index, which should be an integer type.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract PropertyInfo? OnIntegerGet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of both Luau's <c>__newindex</c> method, this is used when writing to a C# type with a number or integer.
		/// String keys go to <see cref="OnMemberSet(Type, string, out RejectionReason)"/>.
		/// <para/>
		/// Note that this is intended for array-like access, so the Luau value is adjusted appropriately such that [1] in Luau is passed to C# as [0] (as
		/// these refer to the same position in the array between the two languages).
		/// </summary>
		/// <param name="declaringType">The type that is being read from or written to.</param>
		/// <param name="indexType">The type of the index, which should be an integer type.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract PropertyInfo? OnIntegerSet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason);

		/// <summary>
		/// Called on initialization when starting up the Luau system, this should return an array including the constructors of every type
		/// which Luau is allowed to use the <c>:Extend()</c> method on. See <see cref="LuauExtensionTypeAttribute"/> for documentation.
		/// <para/>
		/// These constructors are used to generate the child class constructor.
		/// </summary>
		/// <returns></returns>
		public abstract IEnumerable<ConstructorInfo> GetExtendableTypes();

		/// <summary>
		/// Called only for types which return a <see cref="ConstructorInfo"/> in <see cref="GetExtendableTypes"/>, this method should
		/// return all <see langword="virtual"/> <see cref="MethodInfo"/>s which are allowed to be overridden from Luau. Abstract methods
		/// are always included, because it's quite literally impossible to implement an abstract class without implementing all of its
		/// abstract methods.
		/// </summary>
		/// <returns></returns>
		public abstract IEnumerable<(MethodInfo method, string name)> GetAcceptableVirtualMethods(Type type);

	}
}
