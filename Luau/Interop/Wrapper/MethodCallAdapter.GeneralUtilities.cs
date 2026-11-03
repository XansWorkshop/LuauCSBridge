using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Text;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {

		/// <summary>
		///	General purpose utilities that make IL simpler.
		/// </summary>
		private static class GeneralUtilities {

			/// <summary>
			/// A helper method which emits instructions that loads many strings then joins them together. This optimizes by joining adjacent constant strings
			/// together into a single ldstr instruction, intended for use with <see cref="ConstOrLocal{T}"/>.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="strings">One or more literal or parameterized strings.</param>
			internal static void EmitManyStrings(ILGenerator il, params List<ConstOrLocal<string>> strings) {
				StringBuilder currentRun = new StringBuilder();
				int stringsOnStack = 0;
				for (int i = 0; i < strings.Count; i++) {
					ConstOrLocal<string> str = strings[i];
					if (str.isConst) {
						if (str.constValue == string.Empty) continue;
						currentRun.Append(str.constValue);
					} else {
						if (currentRun.Length != 0) {
							il.Emit(OpCodes.Ldstr, currentRun.ToString());
							currentRun.Clear();
							stringsOnStack++; 
							if (stringsOnStack == 4) {
								il.Emit(OpCodes.Call, STRING_CONCAT_4);
								stringsOnStack = 1;
							}
						}
						str.EmitLoad(il);
						stringsOnStack++;
						if (stringsOnStack == 4) {
							il.Emit(OpCodes.Call, STRING_CONCAT_4);
							stringsOnStack = 1;
						}
					}
				}
				if (currentRun.Length != 0) {
					il.Emit(OpCodes.Ldstr, currentRun.ToString());
					currentRun.Clear();
					stringsOnStack++;
				}
				if (stringsOnStack == 2) {
					il.Emit(OpCodes.Call, STRING_CONCAT_2);
					stringsOnStack = 1;
				} else if (stringsOnStack == 3) {
					il.Emit(OpCodes.Call, STRING_CONCAT_3);
					stringsOnStack = 1;
				} else if (stringsOnStack == 4) {
					il.Emit(OpCodes.Call, STRING_CONCAT_4);
					stringsOnStack = 1;
				} else if (stringsOnStack > 4) {
					throw new InvalidOperationException();
				}
			}


			/// <summary>
			/// Emits IL that does a string comparison, and if the two strings are <strong>NOT</strong> equal, will jump to the returnd <see cref="Label"/>.
			/// This will optimize constant comparisons into the <see cref="OpCodes.Br"/> instruction (or no instruction at all).
			/// <para/>
			/// The primary intent of this method is checking the string of a property name.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="left">The first of the two strings to compare.</param>
			/// <param name="right">The second of the two strings to compare.</param>
			/// <param name="comparison">The technique to use when comparing.</param>
			internal static Label EmitStringNotEqualsJump(ILGenerator il, ConstOrLocal<string> left, ConstOrLocal<string> right, StringComparison comparison = StringComparison.Ordinal) {
				if (left.isConst && right.isConst) {
					// Can be optimized into a jump (or nothing).
					string? leftStr = left.constValue;
					string? rightStr = right.constValue;
					if (ReferenceEquals(leftStr, rightStr)) {
						// This will never jump. Just make a dummy label and return it.
						return il.DefineLabel();
					} else if (leftStr is null || rightStr is null) {
						// Not equal tested up above, so this means one is not null.
						// This always jumps.
						return il.EmitJump(OpCodes.Br);
					} else {
						// Neither is null.
						if (leftStr.Equals(rightStr, comparison)) {
							return il.DefineLabel();
						} else {
							return il.EmitJump(OpCodes.Br);
						}
					}
				} else if (left.isConst || right.isConst) {
					// One of the two is constant.
					bool constantIsNull = (left.isConst && left.constValue == null) || (right.isConst && right.constValue == null);
					if (constantIsNull) {
						// Can be optimized.
						if (left.isConst) {
							// Left is null, so we are checking (null != right) aka "right is nonzero"
							right.EmitLoad(il);
							return il.EmitJump(OpCodes.Brtrue);
						} else {
							// See above, except right is null this time (left != null)
							left.EmitLoad(il);
							return il.EmitJump(OpCodes.Brtrue);
						}
					}
				}

				// At this point we have to actually emit the comparison.
				left.EmitLoad(il);
				right.EmitLoad(il);
				il.Emit(OpCodes.Ldc_I4, (int)comparison);
				il.Emit(OpCodes.Call, STRING_EQUALS);
				return il.EmitJump(OpCodes.Brfalse);
			}

			/// <summary>
			/// Emits the IL that raises the common form of error for a property or method not being part of a type. Grammar is modified based on the type and
			/// expected usage.
			/// <para/>
			/// <strong>This method is terminal</strong>. It emits the IL to return/leave.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to emit to.</param>
			/// <param name="stateLocal">The <see cref="LocalBuilder"/> storing the <see cref="LuauState"/>.</param>
			/// <param name="memberName">The name of the property, either in a local variable or in a constant string.</param>
			/// <param name="declaringType">The type that is being indexed.</param>
			/// <param name="memberIsProperty">If true or false, choose specific wording for properties or methods respectively. If null, just use "property/method".</param>
			internal static void EmitRaiseNoSuchMemberError(ILGenerator il, LocalBuilder stateLocal, ConstOrLocal<string> memberName, Type declaringType, bool? memberIsProperty) {
				il.Emit(OpCodes.Ldloc, stateLocal);
				string doesNotHave = declaringType.IsEnum ? "does not have a value named" : "does not declare nor inherit a property or function named";
				List<ConstOrLocal<string>> parts = [$"Type {declaringType} "];
				if (declaringType.IsEnum) {
					parts.Add("does not define a value named '");
					parts.Add(memberName);
					parts.Add("'.");
				} else {
					parts.Add("does not define nor inherit a ");
					if (memberIsProperty.HasValue) {
						if (memberIsProperty.Value) {
							parts.Add("property named '");
						} else {
							parts.Add("method named '");
						}
					} else {
						parts.Add("property/method named '");
					}
					parts.Add(memberName);
					parts.Add("'.");
				}
				EmitManyStrings(il, parts);
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.EmitAutoReturn();
			}

			/// <summary>
			/// Emits the IL that raises the common form of error for a property or method being accessed in the wrong context (i.e. instance member accessed
			/// statically, static member accessed through an instance). Grammar is modified based on the type and expected usage.
			/// <para/>
			/// <strong>This method is terminal</strong>. It emits the IL to return/leave.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to emit to.</param>
			/// <param name="stateLocal">The <see cref="LocalBuilder"/> storing the <see cref="LuauState"/>.</param>
			/// <param name="memberName">The name of the property or method, either in a local variable or in a constant string.</param>
			/// <param name="declaringTypeName">The name of the type that is being indexed.</param>
			/// <param name="memberIsStatic">If true, the member is static (and so the error assumes it was accessed via an instance). If false, it the other way around.</param>
			/// <param name="evidentlyUsedColon">If true, the access appears to have been using ':' instead of '.'</param>
			[Obsolete("Bad design, not generally appliable anyway.")]
			internal static void EmitStaticInstanceInvocationError(ILGenerator il, LocalBuilder stateLocal, ConstOrLocal<string> memberName, ConstOrLocal<string> declaringTypeName, bool memberIsStatic, bool accessIsStatic, bool evidentlyUsedColon, bool memberIsProperty) {
				il.Emit(OpCodes.Ldloc, stateLocal);
				List<ConstOrLocal<string>> parts = [
					memberIsProperty ? "Property '" : "Method '",
					memberName,
					"' is "
				];
				const string VALID_SYNTAX_FALSE_POSITIVE = "If you can see this though, there is a programming error in the engine: This message is encountered only when the syntax is correct. Which isn't an error. Yet here we are.";
				const string IMPOSSIBLE_PROP_ACCESS = "If you can see this though, there is a programming error in the engine: This message implies you somehow used ':' to access a property which is impossible because that's a syntax error. Or you accessed the metatable.";

				if (memberIsStatic) {
					if (accessIsStatic) {
						if (evidentlyUsedColon) {
							if (memberIsProperty) {
								parts.Add($"static. {IMPOSSIBLE_PROP_ACCESS}");
							} else {
								parts.Add($"static. Calling using a colon ':' is for instance methods; You should be using a period '.' instead.");
							}
						} else {
							parts.Add($"static. {VALID_SYNTAX_FALSE_POSITIVE}");
						}
					} else {
						if (evidentlyUsedColon) {
							if (memberIsProperty) {
								parts.Add($"static. {IMPOSSIBLE_PROP_ACCESS}");
							} else {
								// Technically we could also point out "oh, and remember to use . instead of :" but that's a bit much.
								parts.Add($"static. It cannot be called on an instance of this type. You should instead call it on the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself.");
							}
						} else {
							if (memberIsProperty) {
								parts.Add("static. It cannot be referenced from an instance of this type. You should access it from the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself.");
							} else {
								// Same here. "Oh, and you should use ':' on future instance method calls" is confusing *and* a bit much.
								parts.Add($"static. It cannot be called on an instance of this type. You should instead call it on the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself.");
							}
						}
					}
				} else {
					if (accessIsStatic) {
						if (evidentlyUsedColon) {
							if (memberIsProperty) {
								parts.Add($"an instance property. {IMPOSSIBLE_PROP_ACCESS}");
							} else {
								parts.Add("an instance method. It cannot be called on the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself. You must call this on an instance of this type.");
							}
						} else {
							if (memberIsProperty) {
								parts.Add("an instance property. It cannot be referenced on the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself. You must reference it on an instance of this type.");
							} else {
								// Yes, the same message as two blocks up, since technically that would be this one
								// and some reminder to use '.' on static methods, but that's a bit much.
								parts.Add("an instance method. It cannot be called on the ");
								parts.Add(declaringTypeName);
								parts.Add(" table itself. You must call this on an instance of this type.");
							}
						}
					} else {
						if (evidentlyUsedColon) {
							if (memberIsProperty) {
								parts.Add($"an instance property. {IMPOSSIBLE_PROP_ACCESS}");
							} else {
								parts.Add($"an instance method. {VALID_SYNTAX_FALSE_POSITIVE}");
							}
						} else {
							if (memberIsProperty) {
								parts.Add($"an instance property. {VALID_SYNTAX_FALSE_POSITIVE}");
							} else {
								parts.Add($"an instance method. Calling using a period '.' is for static methods; You should be using a colon ':' instead.");
							}
						}
					}
				}
				EmitManyStrings(il, parts);
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.EmitAutoReturn();
			}

			/// <summary>
			/// Emits a common error message which reads <c>Invalid type for parameter '<paramref name="parameterName"/>' (expected <paramref name="expectedTypeName"/>, got <see cref="LuauState.RichTypeNameOf(int)"/>).</c>
			/// (where, of course, <see cref="LuauState.RichTypeNameOf(int)"/> is called to get the given type).
			/// <para/>
			/// <strong>This method is terminal</strong>. It emits the IL to return/leave.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write the error message with.</param>
			/// <param name="stateLocal">The local variable storing the currently executing <see cref="LuauState"/>.</param>
			/// <param name="expectedTypeName">The text to display as the name of the expected type. Traditionally either the result of <see cref="LuauState.TypeNameOf(LuauType)"/>, or a C# type name.</param>
			/// <param name="luauStackIndex">The index of the erroneous value on the Luau stack.</param>
			/// <param name="parameterName">The name of the parameter or variable that the erroneous value would be stored into in C# if it was correct.</param>
			/// <param name="isExtendable">If true, the type is extendable, which edits the message to clarify "or a derived type" in the expected type name.</param>
			/// <param name="overrideGotTypeName">Can be used to force a specific string value for the "got ..." section of the type error.</param>
			internal static void EmitInvalidTypeError(ILGenerator il, LocalBuilder stateLocal, string expectedTypeName, ConstOrLocal<int> luauStackIndex, ConstOrLocal<string> parameterName, bool isExtendable, string? overrideGotTypeName = null) {
				string orDerivedType = isExtendable ? " or a derived type" : string.Empty;
				il.Emit(OpCodes.Ldloc, stateLocal);
				if (parameterName.isConst) {
					if (overrideGotTypeName != null) {
						il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName.constValue}' (expected {expectedTypeName}{orDerivedType}, got {overrideGotTypeName}).");
					} else {
						il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName.constValue}' (expected {expectedTypeName}{orDerivedType}, got ");
						il.Emit(OpCodes.Ldloc, stateLocal);
						luauStackIndex.EmitLoad(il);
						il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
						il.Emit(OpCodes.Ldstr, ").");
						il.Emit(OpCodes.Call, STRING_CONCAT_3);
					}
				} else {
					if (overrideGotTypeName != null) {
						il.Emit(OpCodes.Ldstr, "Invalid type for parameter '");
						parameterName.EmitLoad(il);
						il.Emit(OpCodes.Ldstr, $"' (expected {expectedTypeName}{orDerivedType}, got {overrideGotTypeName}).");
						il.Emit(OpCodes.Call, STRING_CONCAT_3);
					} else {
						il.Emit(OpCodes.Ldstr, "Invalid type for parameter '");
						parameterName.EmitLoad(il);
						il.Emit(OpCodes.Ldstr, $"' (expected {expectedTypeName}{orDerivedType}, got ");
						il.Emit(OpCodes.Call, STRING_CONCAT_3); // Join early...

						il.Emit(OpCodes.Ldloc, stateLocal);
						luauStackIndex.EmitLoad(il);
						il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
						il.Emit(OpCodes.Ldstr, ").");
						il.Emit(OpCodes.Call, STRING_CONCAT_3);
					}
				}
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.EmitAutoReturn();
			}

		}
	}
}
