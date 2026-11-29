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

## 2026-11-28: the Esper Mansion, map layout changes, the ending (Ps2.Motion.cs, Ps2.Map.cs, Ps2.Interact.cs)

Found by the story run: the C version could not get past the Esper Mansion or
reach the ending. Each fix follows the original:

- Obj_MovingEsper (loc_5308): the two Espers at the mansion door step 8 pixels
  aside once spoken to ($C742). They used to block the door for good.
- Obj_CryogenicChamberPart1-5 (loc_4B2A-loc_4DD6): after the Espers' second
  word ($C743 = 2) Lutz's chamber slides open and his scene starts, which also
  ends map event $D. Map event $D used to stay on, freezing the party.
- Obj_Esper (loc_5280) and Obj_Lutz (loc_54B4): the basement Espers leave once
  Lutz is awake, and Lutz is shown only then.
- loc_9258, at the end of map loading: after Climatrol Motavia's lake drains and
  each opened dam floods its valleys; on Dezolis the Prism shows four dungeon
  entrances; in Noah the way opens once Mother Brain is beaten. None of these
  layout changes were made, so the Dezolis dungeons could not be entered.
- Event_AfterMotherBrain (loc_E288) and Event_Earthmen (loc_E2C4): once each
  cutscene ends, the next event follows (the Earthmen, then their speech and
  the ending). The game used to stop after Mother Brain.

Re-recorded: map_2 and misc_1 to misc_12. With all of the above switched off
(a temporary switch, since removed), every file matched the C version's
results again. With only the layout changes off, map_2, misc_1 and misc_6
matched, so those three differ only through the layout changes; the other ten
differ (also) through the new objects and events.

## 2026-11-29: leaving a building (Ps2.Map.cs, ps2_map_transition)

Going into a building, the original keeps the tile the party stands on (asm: loc_6EE6,
Characters_RAM's position) and puts it back there on leaving; the same for the way out of
a dungeon (loc_6F1C, used by the Escapipe). The C version kept the door tile ahead of the
party instead, so on leaving the party stood inside the building's walls and could walk
around in it. Found on a phone build.

Re-recorded: map_2, map_3, map_7, map_11 and misc_1 to misc_12. The engine was otherwise
unchanged since every file last matched (commit 7cebc1d), so these differ only through this.
The map menu check now walks into Rolf's house and back out to test it.
