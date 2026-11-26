using System;
using System.Collections.Generic;
using System.Text;

using Luau.API;

namespace Luau.Native {

	/// <summary>
	/// Garbage Collector operations in Luau
	/// </summary>
	public enum LuauGCOperation {
		/// <summary>
		/// Stops the garbage collector. Has no return value (it should be discarded), and no <c>parameter</c> (pass 0).
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Stop,

		/// <summary>
		/// Restarts the garbage collector. Has no return value (it should be discarded), and no <c>parameter</c> (pass 0).
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Restart,

		/// <summary>
		/// Performs a full garbage-collection cycle. Has no return value (it should be discarded), and no <c>parameter</c> (pass 0).
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Collect,

		/// <summary>
		/// Returns the current amount of memory (in kiB) in use by Luau. Has no <c>parameter</c> (pass 0).
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Count,

		/// <summary>
		/// Returns the remainder of dividing the current amount of bytes of memory in use by Lua by 1024. Has no <c>parameter</c> (pass 0).
		/// Used in tandem with <see cref="Count"/> to get a more precise reading.
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Countb,

		/// <summary>
		/// Returns <c>1</c> if the garbage collector is active. Has no <c>parameter</c> (pass 0).
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		IsRunning,

		/// <summary>
		/// Performs an incremental step of garbage collection. The step "size" is controlled by the <c>parameter</c> (larger values mean more steps) in a non-specified way. 
		/// If you want to control the step size you must experimentally tune the value of data. The function returns <c>1</c> if the step finished a garbage-collection cycle.
		/// <para/>
		/// For crude analogy, consider this to be a kind of "nudge" to the GC, to encourage it to check up on everything and see if it might be a good idea to do something 
		/// about the current memory landscape.
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		Step,

		/// <summary>
		/// Tune GC parameters <c>G</c> (goal, <see cref="SetGoal"/>), <c>S</c> (step multiplier, <see cref="SetStepMultiplier"/>) and step size (<see cref="SetStepSize"/>, 
		/// usually best left ignored). Garbage collection is incremental and tries to maintain the heap size to balance memory and performance overhead.
		/// This overhead is determined by <c>G</c> (goal) which is the ratio between total heap size and the amount of live data in it.
		/// <c>G</c> is specified in percentages; by default G=200% which means that the heap is allowed to grow to ~2x the size of live data.
		/// <para/>
		/// The collector tries to collect <c>S</c>% of allocated bytes by interrupting the application after step size bytes were allocated.
		/// when <c>S</c> is too small, the collector may not be able to catch up and the effective goal that can be reached will be larger.
		/// <c>S</c> is specified in percentages; by default S=200% which means that collector will run at ~2x the pace of allocations.
		/// <para/>
		/// It is recommended to set <c>S</c> in the interval <c>[100 / (G - 100), 100 + 100 / (G - 100))]</c> with a minimum value of <c>150%</c>; for example:
		/// <list type="bullet">
		/// <item>For G=200%, S should be in the interval [150%, 200%]</item>
		/// <item>For G=150%, S should be in the interval [200%, 300%]</item>
		/// <item>For G=125%, S should be in the interval [400%, 500%]</item>
		/// </list>
		/// </summary>
		/// <remarks>
		/// Returns the old step multiplier. The <c>parameter</c> is the percentage as an integer (i.e. 100% is <c>100</c>)
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		SetGoal,

		/// <inheritdoc cref="SetGoal"/>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// <para/>
		/// Returns the old step size multiplier. The <c>parameter</c> is the percentage as an integer (i.e. 100% is <c>100</c>)
		/// </remarks>
		SetStepMultiplier,

		/// <inheritdoc cref="SetGoal"/>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// <para/>
		/// Returns the old step size in kiB. <c>parameter</c> is also measured in kiB (#bytes / 2^10).
		/// </remarks>
		SetStepSize,

		/// <summary>
		/// Return 1 if the GC is in a paused state. Making a GC step (<see cref="Step"/>) in a paused state will resume the GC.
		/// </summary>
		/// <remarks>
		/// This is used in <see cref="LuauState.IssueGCCommand(LuauGCOperation, int)"/>
		/// </remarks>
		IsPaused
	}
}
