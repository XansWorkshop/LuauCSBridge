using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.API.Access;
using Luau.API.Attributes;
using Luau.Implementation.Wrapper.TypeManagement;

using static Godot.TextServer;

namespace Luau.API {
	partial class LuauState {

		/// <summary>
		/// This method is used as part of the initialization sequence and declares all global values 
		/// which store types in the form of a hierarchy of frozen tables, allowing Luau to index types
		/// exactly as you would in C# with a fully qualified name. This pushes the equivalent of
		/// <see langword="global"/> onto the Luau stack.
		/// </summary>
		/// <param name="state">The state to write to.</param>
		/// <param name="stackIndex">The stack index of the table to write to. Can be <see cref="LUA_GLOBALSINDEX"/></param>
		private static void PushNamespaceTable(LuauState state, int stackIndex) {
			NamespaceContainer root = NamespaceContainer.BuildNamespaceTree(MemberAccessMarshals.SelectMany(marshal => marshal.GetExposedTypes()));
			root.PushToLuauState(state, stackIndex);
		}

	}

	internal sealed class NamespaceContainer {

		public readonly NamespaceContainer? parent;

		public readonly Dictionary<string, NamespaceContainer> children = [];

		/// <summary>
		/// Contains only non-generic types in this container.
		/// </summary>
		public readonly Dictionary<string, Type> types = [];

		/// <summary>
		/// Contains bindings from the names of a generic type (excluding its suffix, so i.e. <c>List</c> instead of <c>List`1</c>)
		/// to a dictionary keyed by the number of generic arguments, to the type which is declared.
		/// </summary>
		public readonly Dictionary<string, Dictionary<int, Type>> genericVariants = [];

		public NamespaceContainer(NamespaceContainer? parent) {
			this.parent = parent;
		}

		public NamespaceContainer ResolveOrCreate(string @namespace) {
			const int MAX_NS_DEPTH = 64;
			Span<Range> ranges = stackalloc Range[MAX_NS_DEPTH];
			int count = @namespace.Split(ranges, '.');
			if (count == MAX_NS_DEPTH) throw new NotSupportedException($"Namespace depth too great (more than {MAX_NS_DEPTH - 1} nested namespaces)");

			NamespaceContainer current = this;
			for (int i = 0; i < count; i++) {
				string key = @namespace[ranges[i]];
				if (!current.children.TryGetValue(key, out NamespaceContainer? child)) {
					current.children[key] = child = new NamespaceContainer(current);
				}
				current = child;
			}
			return current;
		}

		public static NamespaceContainer BuildNamespaceTree(IEnumerable<Type> types) {
			Dictionary<string, NamespaceContainer> containerCache = [];
			NamespaceContainer global = new NamespaceContainer(null);
			containerCache[string.Empty] = global;

			foreach (Type type in types) {
				if (!type.IsTypeDefinition) throw new NotSupportedException("Exposed types can only be type definitions, not generic type/method parameters.");
				if (type.Namespace == null) throw new NotSupportedException($"Type {type} does not have a namespace.");
				if (!containerCache.TryGetValue(type.Namespace, out NamespaceContainer? container)) {
					container = global.ResolveOrCreate(type.Namespace);
				}
				if (type.IsGenericTypeDefinition) {
					string nameStart = type.Name[..type.Name.IndexOf('`')];
					if (!container.genericVariants.TryGetValue(nameStart, out Dictionary<int, Type>? variants)) {
						container.genericVariants[nameStart] = variants = [];
					}
					variants[type.GetGenericArguments().Length] = type;
				} else {
					container.types.Add(type.Name, type);
				}
			}

			return global;
		}

		/// <summary>
		/// Pushes this container and all of its children to Luau in the form of a hierarchy of frozen tables.
		/// The root table is left on the stack when this method call is complete. If <paramref name="indexOfParentTable"/> is
		/// <see cref="LuauState.LUA_GLOBALSINDEX"/>, then it is considered the root and will be returned.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to push to.</param>
		/// <param name="indexOfParentTable">The index of the table on the stack which contains this.</param>
		public void PushToLuauState(LuauState state, int indexOfParentTable) {
			indexOfParentTable = state.AbsoluteIndex(indexOfParentTable);
			foreach (KeyValuePair<string, Type> rootTypes in types) {
				string name = rootTypes.Key;
				Type type = rootTypes.Value;
				state.Push(type);
				state.SetField(indexOfParentTable, name);
			}

			foreach (KeyValuePair<string, Dictionary<int, Type>> genericVariants in genericVariants) {
				string rootGenericName = genericVariants.Key;
				Dictionary<int, Type> genericDeclarations = genericVariants.Value;

				state.NewDictionary(genericDeclarations.Count);
				foreach (KeyValuePair<int, Type> genericCountDef in genericDeclarations) {
					int genericParameterCount = genericCountDef.Key;
					Type genericTypeDefinition = genericCountDef.Value;
					state.Push(genericTypeDefinition);
					state.RawSetI(-2, genericParameterCount);
				}
				state.SetTableReadOnly(-1, true);
				state.SetField(indexOfParentTable, rootGenericName);
			}

			foreach (KeyValuePair<string, NamespaceContainer> childData in children) {
				string childName = childData.Key;
				NamespaceContainer child = childData.Value;
				state.NewDictionary(child.children.Count + child.types.Count + child.genericVariants.Count);
				child.PushToLuauState(state, -1);
				state.SetField(indexOfParentTable, childName);
			}

			if (indexOfParentTable != LuauState.LUA_GLOBALSINDEX) {
				state.SetTableReadOnly(indexOfParentTable, true);
			}
		}

	}
}
