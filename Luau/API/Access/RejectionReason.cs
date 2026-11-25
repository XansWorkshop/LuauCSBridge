using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Access {

	/// <summary>
	/// Used by the <see cref="MemberAccessMarshal"/> to indicate why a member was or wasn't accessible, for error messages.
	/// </summary>
	public enum RejectionReason : byte {

		/// <summary>
		/// The member is accessible; there was no rejection.
		/// </summary>
		None,

		/// <summary>
		/// When getting a member, this indicates the member is write-only.
		/// When setting a member, this indicates the member is read-only.
		/// </summary>
		ReadOrWriteOnly,

		/// <summary>
		/// The implementor wishes to inform the caller that this member <em>is</em> valid, but that access to it
		/// has explicitly been denied.
		/// </summary>
		AccessDenied,

		/// <summary>
		/// The implementor wishes to inform the caller that this type cannot be created from Luau.
		/// </summary>
		NotCreatable,

		/// <summary>
		/// This member does not exist, or is not accessible and should be considered non-existent.
		/// </summary>
		NoSuchMember,

		/// <summary>
		/// Indicates the member is not a variable; it is a method or event, not something that stores a value.
		/// </summary>
		MemberNotVariable,

		/// <summary>
		/// This flag can be ORed into a <see cref="RejectionReason"/> to indicate that its decision is final in the 
		/// chain of <see cref="MemberAccessMarshal"/>s. This prevents lower priority, later <see cref="MemberAccessMarshal"/>s 
		/// from handling a member of the given name.
		/// <para/>
		/// This should typically be avoided.
		/// </summary>
		FlagIsFinal = 0x80

	}

	/// <summary>
	/// Helpers for <see cref="RejectionReason"/> enums to build messages or parse values.
	/// </summary>
	public static class RejectionReasonHelpers {

		extension(RejectionReason reason) {

			/// <summary>
			/// If <see langword="true"/>, <see cref="RejectionReason.FlagIsFinal"/> is set.
			/// </summary>
			public bool IsFinal => (reason & RejectionReason.FlagIsFinal) != 0;

			/// <summary>
			/// Creates an appropriate error message string for the provided <paramref name="reason"/>.
			/// </summary>
			/// <param name="typeName">The name of the type being accessed.</param>
			/// <param name="memberName">The name of the member being accessed. Not used in <see cref="RejectionReason.NotCreatable"/></param>
			/// <param name="isIndex">If <see langword="true"/>, the member is being read. Otherwise, it is being written to.</param>
			/// <returns></returns>
			public string MakeErrorMessage(string typeName, string memberName, bool isIndex) {
				return (reason & ~RejectionReason.FlagIsFinal) switch {
					RejectionReason.None => string.Empty,
					RejectionReason.ReadOrWriteOnly => $"'{memberName}' (from type '{typeName}') is {(isIndex ? "write" : "read")}-only. Its value cannot be {(isIndex ? "scanned" : "modified")}.",
					RejectionReason.AccessDenied => $"'{memberName}' (from type '{typeName}') is not accessible to Luau.",
					RejectionReason.NotCreatable => $"Instances of type '{typeName}' cannot be created.",
					RejectionReason.NoSuchMember => $"No such member '{memberName}' exists in type '{typeName}'.",
					RejectionReason.MemberNotVariable => $"'{memberName}' (from type '{typeName}') is not a variable; you cannot set it to something.",
					_ => $"Unknown rejection reason: {reason}"
				};
			}

		}

	}

}
