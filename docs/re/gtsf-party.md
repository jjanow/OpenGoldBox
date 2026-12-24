# Gateway to the Savage Frontier v1.2: the party, creation, training, the camp's menus and rest

Read in s244 (step 7 lane H) against Curse of the Azure Bonds v1.3: units `tpov_00b6`, `010f`, `00fe`, `00ac`, `00c7`. What is not named here is
Curse's (`cotab-start-menu.md` and the notes it names). Tests: `GtsfTownTests`, the Client's `Gtsf*` classes.

## 1. Start menu (`tpov_00b6:03b9`, 14 entries at DS:0D18)

Create, Drop, Modify, Icon, Train, Human Change Classes, View, Add, Remove, Load, Save, Begin, set up joystick and mouse, Exit.

- Nobody in the party: only Create, Add, Load, the joystick and Exit. Load goes once there is a party.
- Train and Change Classes show while $7EA8 is not 0; Begin sets it to 0. Add shows below six player characters.
- Remove of an NPC goes to Drop. A party emptied by Remove starts over (`tpov_0067:0a24`).
- Exit asks once more when the party is not saved.
- Add (`:39bf`) opens on its roster list; who is in the party is marked with a star. The test is Curse's.

## 2. Creation

- `:110a..1266`: two classes divide the starting experience by 2, three by 3. It is 3000 in all; class 16 gets half. 35 platinum.
- Modify (`:2b9a`): Curse's, for a character with 0, 1000, 1500 or 3000 experience. An empty name gets a default.

## 3. Training (`:5152`) and levels (`tpov_010f`)

- 1000 gold a level, Curse's rules, and a highest level for each class (`tpov_010f:1580`): cleric 6, druid 6, fighter 8, paladin 8, ranger 7, mage 6,
  thief 8, the eighth class 8. `tpov_010f:14e9` has no caller.
- What a level gives (`:0000`, `:068b`, `:0b01`, `:03bf`) is Curse's.
- A human changes class (`:0f14`): only a human of one class, with a line when refused; the 0x51 memorised bytes are cleared.

## 4. Camp

- Alter: Order, Drop, Speed, Icon, Level (`gtsf-town.md` section 2). An NPC's icon can't be changed (`tpov_00ac:1fb7`).
- The camp's text (`:2b28`) names the mission: $4D02 (after the ending), $4C21, and bits 0 to 3 of $4C27, a line for each statuette still to be destroyed.
- Magic is refused with its own lines where the area forbids casting (`:03b6`).

## 5. Rest (`tpov_00c7`)

- A spell is ready (`:08c7` memorised, `:09b1` scribed) only for a member in play (record 0x196) and while DS:1048 is not 0; DS:104A keeps it quiet.
- FIX ends by finishing every pending spell at once (`:0b04`).
- The time editor (`:0000`, `:0646`, `:06c1`) is a screen; the shell has its own.

## 6. Open

- `[?]` DS:A1CE and DS:A1D0, switches of the debug menu (`tpov_00a6`), are not carried over.
