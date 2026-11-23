using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Native {

#if false	

	enum luarequire_NavigateResult {
		NAVIGATE_SUCCESS,
		NAVIGATE_AMBIGUOUS,
		NAVIGATE_NOT_FOUND
	}

	/// <summary>
	/// Functions returning WRITE_SUCCESS are expected to set their size_out argument
	/// to the number of bytes written to the buffer. If WRITE_BUFFER_TOO_SMALL is
	/// returned, size_out should be set to the required buffer size.
	/// </summary>
	enum luarequire_WriteResult {
		WRITE_SUCCESS,
		WRITE_BUFFER_TOO_SMALL,
		WRITE_FAILURE
	}

	/// <summary>
	/// Represents whether a configuration file is present, and if so, its syntax.
	/// </summary>
	enum luarequire_ConfigStatus {
		CONFIG_ABSENT,
		CONFIG_AMBIGUOUS, // Signals the presence of multiple configuration files.
		CONFIG_PRESENT_JSON,
		CONFIG_PRESENT_LUAU,
	}

	/// <summary>
	/// Require-by-string assumes that the context in which it is embedded adheres to
	/// a particular structure.
	/// <para/>
	/// Each component in a require path either represents a module or a directory.
	/// Modules contain Luau code, whereas directories serve solely as organizational
	/// units. For the purposes of navigation, both modules and directories are
	/// functionally identical: modules and directories can both have children, which
	/// could themselves be modules or directories, and both types can have at most
	/// one parent, which could also be either a module or a directory.
	/// <para/>
	/// Without more context, it is impossible to tell which components in a given
	/// path "./foo/bar/baz" are modules and which are directories. To provide this
	/// context, the require-by-string runtime library must be opened with a
	/// luarequire_Configuration object, which defines the navigation behavior of the
	/// context in which Luau is embedded.
	/// <para/>
	/// Calls to to_parent and to_child signal a move up or down the context's
	/// hierarchy. The context is expected to maintain an internal state so that
	/// when is_module_present is called, require-by-string can determine whether it
	/// is currently pointing at a module or a directory.
	/// <para/>
	/// In a conventional filesystem context, "modules" map either to *.luau files or
	/// to directories on disk containing an init.luau file, whereas "directories"
	/// map to directories on disk not containing an init.luau file. In a more
	/// abstract context, a module and a directory could be represented by any
	/// nestable code unit and organizational unit, respectively.
	/// <para/>
	/// Require-by-string's runtime behavior can be additionally be configured in
	/// configuration files, such as .luaurc or .config.luau files in a filesystem
	/// context. The presence of a configuration file in the current context is
	/// signaled by the get_config_status function. Both modules and directories can
	/// contain configuration files; however, note that a given configuration file's
	/// scope is limited to the descendants of the module or directory in which it
	/// resides. In other words, when searching for a relevant configuration file for
	/// a given module, the search begins at the module's parent context and proceeds
	/// up the hierarchy from there, resolving to the first configuration file found.
	/// </summary>
	unsafe struct luarequire_Configuration {

		/// <summary>
		/// Returns whether requires are permitted from the given chunkname.
		/// <para/>
		/// Parameters: state, context, requirer_chunkname (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, bool> is_require_allowed;

		/// <summary>
		/// Resets the internal state to point at the requirer module.
		/// <para/>
		/// Parameters: state, context, requirer_chunkname (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, luarequire_NavigateResult> reset;

		/// <summary>
		/// Resets the internal state to point at an aliased module, given its exact
		/// path from a configuration file. This function is only called when an
		/// alias's path cannot be resolved relative to its configuration file.
		/// <para/>
		/// Parameters: state, context, path (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, luarequire_NavigateResult> jump_to_alias;

		/// <summary>
		/// Provides an initial alias override opportunity prior to searching for
		/// configuration files. If NAVIGATE_SUCCESS is returned, the internal state
		/// must be updated to point at the aliased location. Can be left undefined.
		/// <para/>
		/// Parameters: state, context, alias_unprefixed (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, luarequire_NavigateResult> to_alias_override;

		/// <summary>
		/// Provides a final opportunity to resolve an alias if it cannot be found in
		/// configuration files. If NAVIGATE_SUCCESS is returned, the internal state
		/// must be updated to point at the aliased location. Can be left undefined.
		/// <para/>
		/// Parameters: state, context, alias_unprefixed (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, luarequire_NavigateResult> to_alias_fallback;

		/// <summary>
		/// Navigates through the context by making mutations to the internal state.
		/// <para/>
		/// Parameters: state, context
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, luarequire_NavigateResult> to_parent;

		/// <summary>
		/// Navigates through the context by making mutations to the internal state.
		/// <para/>
		/// Parameters: state, context, name (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, luarequire_NavigateResult> to_child;

		/// <summary>
		/// Returns whether the context is currently pointing at a module.
		/// <para/>
		/// Parameters: state, context
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, bool> is_module_present;

		/// <summary>
		/// Provides a chunkname for the current module. This will be accessible
		/// through the debug library. This function is only called if is_module_present
		/// returns true.
		/// <para/>
		/// Parameters: state, context, buffer (const char*), buffer_size, size_out
		/// <para/>
		/// For information on size_out, see <see cref="luarequire_WriteResult"/>
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, size_t, size_t*, luarequire_WriteResult> get_chunkname;

		/// <summary>
		/// Provides a loadname that identifies the current module and is passed to
		/// load. This function is only called if is_module_present returns true.
		/// <para/>
		/// Parameters: state, context, buffer (const char*), buffer_size, size_out
		/// <para/>
		/// For information on size_out, see <see cref="luarequire_WriteResult"/>
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, size_t, size_t*, luarequire_WriteResult> get_loadname;

		/// <summary>
		/// Provides a cache key representing the current module. This function is
		/// only called if is_module_present returns true.
		/// <para/>
		/// Parameters: state, context, buffer (const char*), buffer_size, size_out
		/// <para/>
		/// For information on size_out, see <see cref="luarequire_WriteResult"/>
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, size_t, size_t*, luarequire_WriteResult> get_cache_key;

		/// <summary>
		/// Returns whether a configuration file is present in the current context,
		/// and if so, its syntax. If not present, require-by-string will call
		/// to_parent until either a configuration file is present or
		/// NAVIGATE_FAILURE is returned (at root).
		/// <para/>
		/// Parameters: state, context
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, luarequire_ConfigStatus> get_config_status;

		/// <summary>
		/// Parses the configuration file in the current context for the given alias
		/// and returns its value or WRITE_FAILURE if not found. This function is
		/// only called if get_config_status returns true. If this function pointer
		/// is set, get_config must not be set. Opting in to this function pointer
		/// disables parsing configuration files internally and can be used for finer
		/// control over the configuration file parsing process.
		/// <para/>
		/// Parameters: state, context, alias (const char*), buffer (const char*), buffer_size, size_out
		/// <para/>
		/// For information on size_out, see <see cref="luarequire_WriteResult"/>
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, byte*, size_t, size_t*, luarequire_WriteResult> get_alias;

		/// <summary>
		/// Provides the contents of the configuration file in the current context.
		/// This function is only called if get_config_status does not return
		/// CONFIG_ABSENT. If this function pointer is set, get_alias must not be
		/// set. Opting in to this function pointer enables parsing configuration
		/// files internally.
		/// <para/>
		/// Parameters: state, context, buffer (const char*), buffer_size, size_out
		/// <para/>
		/// For information on size_out, see <see cref="luarequire_WriteResult"/>
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, size_t, size_t*, luarequire_WriteResult> get_config;

		/// <summary>
		/// Returns the maximum number of milliseconds to allow for executing a given
		/// Luau-syntax configuration file. This function is only called if
		/// get_config_status returns CONFIG_PRESENT_LUAU and can be left undefined
		/// if support for Luau-syntax configuration files is not needed. A default
		/// value of 2000ms is used. Negative values are treated as infinite.
		/// <para/>
		/// Parameters: state, context
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, int> get_luau_config_timeout;

		/// <summary>
		/// Executes the module and places the result on the stack. Returns the
		/// number of results placed on the stack. Returning -1 directs the requiring
		/// thread to yield. In this case, this thread should be resumed with the
		/// module result pushed onto its stack.
		/// <para/>
		/// For modules that use export, call luarequire_createplaceholder(L) after
		/// compile to enable cyclic require support.
		/// <para/>
		/// Parameters: state, context, path (const char*), chunkname (const char*), loadname (const char*)
		/// </summary>
		public delegate* unmanaged<PLuaState, void*, byte*, byte*, byte*, int> load;
	}

#endif

}
