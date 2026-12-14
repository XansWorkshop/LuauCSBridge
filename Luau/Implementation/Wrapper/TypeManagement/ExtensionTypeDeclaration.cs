using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Luau.API;
using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Types;
using Luau.Implementation.Wrapper.IL.ExtensionTypeSystem;

namespace Luau.Implementation.Wrapper.TypeManagement {

	/// <summary>
	/// Represents the metadata of a Luau type declaration.
	/// </summary>
	[ExposeToLuau]
	internal unsafe sealed class ExtensionTypeDeclaration {

		internal static readonly MethodInfo STORE_DELEGATE_HELPER = typeof(ExtensionTypeDeclaration).GetMethod(nameof(StoreDelegateHelper), BindingFlags.NonPublic | BindingFlags.Instance)!;

		private static readonly Dictionary<int, ExtensionTypeDeclaration> TYPEDEFS = [];

		private static readonly Lock TYPE_LOCK = new Lock();

		/// <summary>
		/// The <see cref="API.Types.TypeWrapper"/> instance which contains this <see cref="ExtensionTypeDeclaration"/>.
		/// </summary>
		public TypeWrapper TypeWrapper { get; }

		/// <summary>
		/// The custom name of the class, provided in the Extend() method.
		/// </summary>
		public string? DisplayName { get; }

		/// <summary>
		/// The function passed into Extend() which implements the API.
		/// </summary>
		public StrongFunctionReference APIDeclarationFunction { get; }

		/// <summary>
		/// The table passed into the <see cref="APIDeclarationFunction"/>.
		/// </summary>
		public StrongTableReference API { get; }

		/// <summary>
		/// The returned function from the <see cref="APIDeclarationFunction"/>, which is used as a custom constructor.
		/// </summary>
		public StrongFunctionReference? CustomConstructorBehavior { get; }

		/// <summary>
		/// The C# <see cref="TypeWrapper"/> that this extends. This is the type decorated with <see cref="LuauExtensionTypeAttribute"/>.
		/// This is a shortcut to referencing <see cref="TypeWrapper.CSharpType"/> on <see cref="TypeWrapper"/>
		/// <para/>
		/// If this is a nested Luau type (i.e. extends another Luau type), this is still defined.
		/// </summary>
		public Type ParentCSharpType => TypeWrapper.CSharpType;

		/// <summary>
		/// The Luau Type that this extends, or <see langword="null"/> if this extends a C# <see cref="TypeWrapper"/>.
		/// </summary>
		public ExtensionTypeDeclaration? ParentLuauType { get; }

		/// <summary>
		/// The reference number of this object in the global state's memory. This refers to a table:
		/// <para/>
		/// {displayName, initializer, apiTable, customCtor, this (GCHandle as LightUserdata)}
		/// </summary>
		internal int RefNumber { get; }

		/// <summary>
		/// Returns a <see cref="ExtensionTypeDeclaration"/> by its type ID, if it exists.
		/// </summary>
		/// <param name="id"></param>
		/// <returns></returns>
		public static ExtensionTypeDeclaration? TryGetTypeByID(int id) {
			TYPEDEFS.TryGetValue(id, out ExtensionTypeDeclaration? declaration);
			return declaration;
		}

		/// <summary>
		/// Creates the table storing the extension type. This object should be stored in a <see cref="UserdataHandle"/>
		/// tagged with type <see cref="LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER"/>
		/// </summary>
		/// <param name="state"></param>
		/// <exception cref="NotSupportedException"></exception>
		internal ExtensionTypeDeclaration(LuauState state) {
			lock (TYPE_LOCK) {
				// Assume state is locked.
				// This is the invocation of the :Extend() method

				state.AssertIsUserData("self", 1, false);
				state.AssertIsString("displayName", 2, true);
				state.AssertIsFunction("initializer", 3, false);

				// Make the cache table: {displayName, initializer, apiTable, customCtor, this (GCHandle as LightUserdata)}
				state.NewArray(5);
				int storageArray = state.GetTop();
				if (state.GetUserdataTag(1) != LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
					throw state.EError($"Cannot call Extend unless the value is a C# class or existing Luau extension class.");
				}

				TypeWrapper baseType = state.TypeOfUserdata(1)!;
				TypeWrapper = new TypeWrapper(baseType.CSharpType, this);
				ParentLuauType = baseType.LuauType;

				state.PushValue(2);
				DisplayName = state.ToStringExplicit(-1)!;
				state.RawSetI(storageArray, 1);

				state.PushValue(3);
				state.Dup(); // Duplicate this, we need it to invoke it later on.
				APIDeclarationFunction = state.ToFunction(-1)!;
				state.RawSetI(storageArray, 2);

				// NOTE: For inherited types we need to do something special:
				if (baseType.IsCustomType) {
					// ...later. We will do something special later.
					throw new NotSupportedException("Cannot extend an extension type at this time.");
				} else {
					state.NewDictionary(16);
				}
				state.Dup(); // Also duplicate this, it's the one argument passed to the function.
				API = state.ToTable(-1)!;
				state.RawSetI(storageArray, 3);

				// The storage table is almost done. Now we just need to run the API declaration function...
				// At this point, the API declaration function is on the stack, followed by the API table.
				// We want to call with that table, and receive one return value:
				state.Call(1, 1);

				// At this point, the constructor function is on the stack. Maybe.
				// The initializer function has the option to return a callback which is invoked at the end of the constructor of the custom type,
				// for additional logic.
				bool isNotNil = !state.IsNil(-1);
				if (!state.IsFunction(-1) && isNotNil) {
					throw state.EError("Class initializer function must return either a function, or nil, containing code to run in the class constructor.");
				} else if (isNotNil) {
					CustomConstructorBehavior = new StrongFunctionReference(state, -1);
					state.RawSetI(storageArray, 4); // Now store the function as well.
				}

				// Store this
				GCHandle @this = GCHandle.Alloc(this);
				state.PushLightUserdata((void*)GCHandle.ToIntPtr(@this));
				state.RawSetI(storageArray, 5);

				// Now the storage array is all that's left on the stack. Lock it, store it by handle under the global state
				// which will allow it to be portable to other states due to how this system creates child states.
				state.SetTableReadOnly(-1, true);
				RefNumber = state.Ref();
				TYPEDEFS[RefNumber] = this;

				// Lock down the API table to inform programmers that they can't change it after the class is initialized.
				state.PushTable(API);
				state.SetTableReadOnly(-1, true);
				state.Pop();
			}
		}

		/// <summary>
		/// Creates the provided delegate type <typeparamref name="TDelegate"/> for the constructor callback,
		/// or returns <see langword="null"/> if there is no constructor.
		/// </summary>
		/// <typeparam name="TDelegate"></typeparam>
		/// <returns></returns>
		public TDelegate? CreateConstructorDelegate<TDelegate>() where TDelegate : Delegate {
			if (CustomConstructorBehavior != null) {
				return CustomConstructorBehavior.CreateDelegate<TDelegate>();
			}
			return null;
		}

		/// <summary>
		/// This method is given a reference to this <typeparamref name="TSelf"/> instance, the name of the method, and a lambda expression which returns the placeholder
		/// <typeparamref name="TDelegate"/> field or property. The lambda expression is parsed to discover the field/property in question, and it is automatically
		/// set for you, even if it is read-only or only has a getter.
		/// <para/>
		/// In general, the intent is for the C# code to look a bit like this:
		/// <code language="cs">
		/// // The class body:
		/// public override string MyMethod(int value) => _myMethodOverride != null ? _myMethodOverride(value) : base.MyMethod(value);
		/// private readonly Func&lt;int, string&gt;? _myMethodOverride;
		/// 
		/// // Inside your parameterless constructor:
		/// extTypeDecl.ResolveOverride(this, nameof(MyMethod), @this => @this._myMethodOverride);
		/// // ^ This will automatically set the field or property for you.
		/// </code>
		/// </summary>
		/// <typeparam name="TSelf"></typeparam>
		/// <typeparam name="TDelegate"></typeparam>
		/// <param name="this">A reference to the extension instance being constructed.</param>
		/// <param name="memberName">The name of the member to override.</param>
		/// <param name="lambdaToProperty">A lambda expression which points to the property that stores the action/function equivalent to the method <c>o =&gt; o.CustomMethodFunc</c>.</param>
		/// <param name="isRequired">If true, the method this represents is abstract or otherwise required.</param>
		/// <returns></returns>
		public TDelegate? ResolveOverride<TSelf, TDelegate>(TSelf @this, string memberName, Expression<Func<TSelf, TDelegate>> lambdaToProperty, bool isRequired = false) where TDelegate : Delegate {
			MemberInfo propOrField = GetPropOrFieldInfoForSet(lambdaToProperty);
			StrongFunctionReference? function = API.RawGetField<StrongFunctionReference>(memberName);
			if (isRequired && function == null) throw new InvalidOperationException($"Unable to locate a method named '{memberName}', which is abstract or otherwise required for function.");
			TDelegate? @delegate = function?.CreateDelegate<TDelegate>();

			if (propOrField is FieldInfo field) {
				field.SetValue(@this, @delegate);
			} else if (propOrField is PropertyInfo property) {
				if (property.SetMethod == null) {
					FieldInfo? backingField = property.DeclaringType!.GetField($"<{property.Name}>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
					if (backingField != null) {
						backingField.SetValue(@this, @delegate);
					} else {
						throw new InvalidOperationException($"Cannot set property, and failed to find automatic backing field for, '{property.Name}'");
					}
				} else {
					property.SetValue(@this, @delegate);
				}
			}
			return @delegate;
		}

		/// <summary>
		/// Used by the <see cref="ExtensionTypeAssemblyGenerator"/>, this is a helper method that can be invoked by
		/// the generated constructor to set the appropriate backing field automatically. This way, the IL for this
		/// behavior doesn't need to be duplicated and generated every time.
		/// <para/>
		/// As a reminder, the generated constructor accepts <see cref="ExtensionTypeDeclaration"/> as its first parameter
		/// which is how this method gets called.
		/// </summary>
		/// <param name="this">The instance of the generated extension type to set the field on.</param>
		/// <param name="methodName">The name of the method to override, to find in the Luau table.</param>
		/// <param name="field">A handle to the field that stores the delegate.</param>
		/// <param name="isRequired">If <see langword="true"/>, the method is abstract and so an API declaration <strong>must</strong> be declared.</param>
		internal void StoreDelegateHelper(object @this, string methodName, RuntimeFieldHandle field, bool isRequired) {
			FieldInfo realField = FieldInfo.GetFieldFromHandle(field);
			StrongFunctionReference? function = API.RawGetField<StrongFunctionReference>(methodName);
			Delegate? value = function?.CreateDelegate(realField.FieldType);
			if (value == null && isRequired) {
				throw new ArgumentException($"API does not declare a function :{methodName}(...), which is an abstract method. It must be defined.");
			}
			realField.SetValue(@this, value);
		}

		/// <summary>
		/// Determines if this <see cref="ExtensionTypeDeclaration"/> inherits from the provided C# <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The C# type that this might extend.</param>
		/// <returns></returns>
		public bool IsAssignableTo(Type type) {
			return ParentCSharpType.IsAssignableTo(type);
		}

		/// <summary>
		/// Determines if this <see cref="ExtensionTypeDeclaration"/> inherits from or is equal to the provided Luau <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The Luau custom type that this might be equal to or extend.</param>
		/// <returns></returns>
		public bool IsAssignableTo(ExtensionTypeDeclaration type) {
			if (type == this) {
				return true;
			} else if (ParentLuauType != null) {
				if (ParentLuauType == type) {
					// The direct parent of this type is the type in question.
					return true;
				} else {
					return ParentLuauType.IsAssignableTo(type);
				}
			}
			// Once we exceed the space of Luau types and get into C# types, we've already failed.
			// It is impossible for Luau types to be assignable if only their C# type matches.
			// In the best case scenario, the two Luau types are children of the same base type.
			// But even still, these are not assignable, so:
			return false;
		}

		/// <inheritdoc/>
		public override string ToString() {
			return $"LuauType[Name=\"{DisplayName}\", From={ParentCSharpType.FullName}, Extends={ParentLuauType?.ToString() ?? "N/A"}]";
		}

		/// <summary>
		/// Reads an expression to get the property name.
		/// </summary>
		/// <param name="lambda"></param>
		/// <returns></returns>
		/// <exception cref="ArgumentException"></exception>
		private static MemberInfo GetPropOrFieldInfoForSet<TSource, TValue>(Expression<Func<TSource, TValue>> lambda) {
			if (lambda.Body is not MemberExpression member) {
				throw new ArgumentException($"Expression '{lambda}' refers to a method, not a property.");
			}
			if (member.Member is PropertyInfo propInfo) {
				if (propInfo.SetMethod == null) {
					// Wait:
					if (FindDefaultBackingField(propInfo) is FieldInfo backingField) {
						return backingField;
					} else {
						throw new ArgumentException($"Expression '{lambda}' refers to a property with no set/init block, and which does not use the automatic backing field.");
					}
				} else if (propInfo.SetMethod.IsStatic) {
					throw new ArgumentException($"Expression '{lambda}' refers to a property which is static.");
				}
			} else if (member.Member is FieldInfo fieldInfo) {
				if (fieldInfo.IsStatic) {
					throw new ArgumentException($"Expression '{lambda}' refers to a field which is static.");
				}
			}
			return member.Member;
		}

		/// <summary>
		/// If the provided property is an auto-property, where the C# compiler generates a backing field,
		/// this will attempt to locate the backing field by using the standard naming convention.
		/// <para/>
		/// Returns <see langword="null"/> if no such field was found.
		/// </summary>
		/// <remarks>
		/// The specific field this searches for is <c>&lt;<see cref="MemberInfo.Name"/>&gt;k__BackingField</c>
		/// </remarks>
		/// <param name="property"></param>
		/// <returns></returns>
		internal static FieldInfo? FindDefaultBackingField(PropertyInfo property) {
			return property.DeclaringType?.GetField($"<{property.Name}>k__BackingField", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
		}
	}

}