# Gateway to the Savage Frontier (DOS v1.2): save files

Read from `GAME.OVR` (units of `~/snap/ghidra/common/gtsf12`) and compared with Curse v1.3's routines instruction by instruction.

## 1. `savgam` + letter + `.dat`

Curse's file, byte for byte: 13,149 bytes (`cotab-character-format.md` "Save game"). The writer `tpov_00b0:3e11` differs from Curse's
`tpov_00a1:3f5e` only in addresses and in the vault copy at its end. After the wall sets come the member count (1 byte) and the eight
41-byte member stems (`CHRDAT` + letter + number), which the survey had left open.

- The mode bytes (offsets 12806 and 12807, DS:5D8B and 5D8A): Gateway explores in mode 3, the engine numbers it 4; the codec translates.
- The loader `tpov_00b0:35f6` does not test $4BE6: whenever the saved mode is not 0 it reads the map $4BC5 (first wall set's id above 0)
  and each wall set with an id above 0. Curse's picture 121 does not exist here.
- Members: `.sav` (422 bytes), `.swg` (63 an item), `.fx` (9 an effect); roster files `.guy`. LoadChar `:1fd6` takes the source DS:88AA:
  0 Gateway, 1 Pool of Radiance, 2 Hillsfar.

## 2. The vault

`tpov_0044:0076` works on `vault.dat` in the save folder: seven money dwords (DS:822C, copper to jewelry), then 63-byte items in list
order. The reader stops at the first record that is not whole; a missing file is an empty vault. Leaving the vault writes the file whole.

The save writer copies `vault.dat` to `vault.` + letter, the loader copies it back; the copier `:347a` erases its target when the source is
missing, so a slot saved without a vault loads without one. In the engine the vault belongs to the save (`GtsfVault`, `PorGame.GtsfVaultFile`).

## 3. New game

`tpov_0067:0a24`: square 7, 13, facing 2 every time (Curse: 0 at the start-up), speed 4, mode 3; `:010f` sets $4CF4, the difficulty, to 2.
