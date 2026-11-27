# Changes to the recorded results

The files here were recorded from the C version. Where the C# was later made
*more* faithful to the original game than the C was, the affected files were
re-recorded from the C#, after checking that the state differs only as intended.

## 2026-11-27: Darum and Teim (Ps2.Motion.cs, map_object)

The C version left every story figure standing for good. The original removes
them in their setup routine (asm: Obj_Darum loc_4E2A, Obj_Teim loc_4F36):
Darum once Teim has met him (event $05), Teim in the Darum tube unless the
cutscene placed her, and Teim in her cell once taken (event $17). Without
this, Darum blocked the tube to Oputa for the rest of the game.

Re-recorded: misc_1, misc_3, misc_5, misc_6, misc_8, misc_10. At the first
differing step of each, a full state dump with and without the fix differed
only in map objects 0 and 1 on the Darum tube (map 14): Teim (id $2A) gone
in all six, Darum (id $29) gone exactly when event $05 was set.
