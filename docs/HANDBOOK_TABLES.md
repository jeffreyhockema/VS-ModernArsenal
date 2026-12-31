# Modern Arsenal tables

The long tables behind the in-game handbook: hits to kill, ballistics, reloading data and more. Generated from the game data by `tools/datagen/handbook-layout.js`; do not edit.

## Shots to kill

**How many hits does it take?**  
Standard load of each gun, hits to kill at 10, 50 and 100 m: **body / head**. Realistic ballistics, vanilla armor ignored, every bullet hits, server defaults. Shotgun patterns count the pellets that land in a torso (40 % of the creature width) or head (12 cm radius for a human-sized head, larger on bigger creatures), so a shotgun gets worse fast with range. Damage falls with the bullet energy, so the 100 m column is the long-range cost of a small round. A dash means the bullet is spent before that range.

**Targets, in the order of the numbers**  
wolf (15 HP), bear (polar, the toughest) (66 HP), drifter (12 HP), deep drifter (16 HP), tainted drifter (22 HP), corrupt drifter (30 HP), nightmare drifter (40 HP), player (15 HP), Eidolon (500 HP), Erel (200 HP), double-headed drifter (storm boss) (54 HP), deepsplit shiver (storm boss) (60 HP).

Everything from the Eidolon onwards is a boss. The server setting **BossDamageMult** scales all Modern Arsenal damage (guns, grenades, rockets) to bosses; this table uses its default, 0.17 (about a sixth of the damage), so at 1 a boss needs about a sixth of the hits shown. A boss may have no head zone, then the head number does not apply.

**AK-47** (7.62x39, 8.5 damage, headshot x1.6)  
10 m: 2/2, 8/5, 2/1, 2/2, 3/2, 4/3, 5/3, 2/2, 352/220, 141/88, 39/24, 43/27  
50 m: 2/2, 9/6, 2/1, 3/2, 3/2, 4/3, 6/4, 2/2, 377/236, 151/95, 41/26, 46/29  
100 m: 3/2, 10/6, 2/2, 3/2, 4/2, 5/3, 6/4, 3/2, 412/258, 165/103, 45/28, 50/31

**Browning Automatic Rifle** (.30-06, 10 damage, headshot x1.4)  
10 m: 2/2, 7/5, 2/1, 2/2, 3/2, 4/3, 5/3, 2/2, 298/213, 119/85, 33/23, 36/26  
50 m: 2/2, 7/5, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 311/222, 125/89, 34/24, 38/27  
100 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 328/235, 132/94, 36/26, 40/29

**Barrett M82** (.50 BMG, 45 damage, headshot x2)  
10 m: 1/1, 2/1, 1/1, 1/1, 1/1, 1/1, 1/1, 1/1, 66/33, 27/14, 8/4, 8/4  
50 m: 1/1, 2/1, 1/1, 1/1, 1/1, 1/1, 1/1, 1/1, 68/34, 27/14, 8/4, 9/5  
100 m: 1/1, 2/1, 1/1, 1/1, 1/1, 1/1, 1/1, 1/1, 70/35, 28/14, 8/4, 9/5

**Desert Eagle** (.50 AE, 14 damage, headshot x1.7)  
10 m: 2/1, 5/3, 1/1, 2/1, 2/1, 3/2, 3/2, 2/1, 218/128, 87/52, 24/14, 27/16  
50 m: 2/1, 6/4, 2/1, 2/1, 2/2, 3/2, 4/2, 2/1, 250/147, 100/59, 27/16, 30/18  
100 m: 2/1, 7/4, 2/1, 2/1, 3/2, 3/2, 4/3, 2/1, 293/173, 117/69, 32/19, 36/21

**M1 Garand** (.30-06, 10.5 damage, headshot x1.6)  
10 m: 2/1, 7/4, 2/1, 2/1, 3/2, 3/2, 4/3, 2/1, 284/177, 114/71, 31/20, 34/22  
50 m: 2/1, 7/5, 2/1, 2/2, 3/2, 4/2, 5/3, 2/1, 296/185, 119/74, 32/20, 36/23  
100 m: 2/1, 8/5, 2/1, 2/2, 3/2, 4/2, 5/3, 2/1, 313/196, 125/79, 34/22, 38/24

**Mauser Karabiner 98k** (7.92x57mm Mauser, 16.5 damage, headshot x2.2)  
10 m: 1/1, 5/2, 1/1, 1/1, 2/1, 2/1, 3/2, 1/1, 180/82, 72/33, 20/9, 22/10  
50 m: 1/1, 5/2, 1/1, 2/1, 2/1, 2/1, 3/2, 1/1, 187/85, 75/34, 21/10, 23/11  
100 m: 1/1, 5/2, 1/1, 2/1, 2/1, 2/1, 3/2, 1/1, 196/89, 79/36, 22/10, 24/11

**Lewis Gun** (.303 British, 9.5 damage, headshot x1.4)  
10 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 313/224, 126/90, 34/25, 38/27  
50 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 327/234, 131/94, 36/26, 40/28  
100 m: 2/2, 8/6, 2/2, 2/2, 3/2, 4/3, 5/4, 2/2, 345/246, 138/99, 38/27, 42/30

**M1911A1** (.45 ACP, 6 damage, headshot x1.6)  
10 m: 3/2, 12/7, 3/2, 3/2, 4/3, 6/4, 7/5, 3/2, 496/310, 199/124, 54/34, 60/38  
50 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 8/5, 3/2, 517/323, 207/130, 56/35, 62/39  
100 m: 3/2, 13/8, 3/2, 3/2, 5/3, 6/4, 8/5, 3/2, 543/340, 218/136, 59/37, 66/41

**M249 SAW** (5.56x45, 6 damage, headshot x1.4)  
10 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 7/5, 3/2, 497/355, 199/142, 54/39, 60/43  
50 m: 3/2, 12/9, 3/2, 3/3, 4/3, 6/4, 8/6, 3/2, 523/374, 209/150, 57/41, 63/45  
100 m: 3/3, 13/9, 3/2, 4/3, 5/3, 6/5, 8/6, 3/3, 558/399, 224/160, 61/44, 67/48

**M40A3** (7.62x51, 17 damage, headshot x2.5)  
10 m: 1/1, 4/2, 1/1, 1/1, 2/1, 2/1, 3/1, 1/1, 175/70, 70/28, 19/8, 21/9  
50 m: 1/1, 5/2, 1/1, 1/1, 2/1, 2/1, 3/1, 1/1, 184/74, 74/30, 20/8, 22/9  
100 m: 1/1, 5/2, 1/1, 2/1, 2/1, 2/1, 3/2, 1/1, 194/78, 78/32, 21/9, 24/10

**M4A1** (5.56x45, 6.5 damage, headshot x1.6)  
10 m: 3/2, 11/7, 2/2, 3/2, 4/3, 5/3, 7/4, 3/2, 459/287, 184/115, 50/31, 55/35  
50 m: 3/2, 11/7, 2/2, 3/2, 4/3, 5/4, 7/5, 3/2, 483/302, 194/121, 53/33, 58/37  
100 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 8/5, 3/2, 516/323, 207/129, 56/35, 62/39

**M9 Beretta** (9mm, 5 damage, headshot x1.6)  
10 m: 4/2, 14/9, 3/2, 4/3, 5/3, 7/4, 9/6, 4/2, 605/378, 242/152, 66/41, 73/46  
50 m: 4/3, 15/10, 3/2, 4/3, 5/4, 7/5, 10/6, 4/3, 665/416, 266/167, 72/45, 80/50  
100 m: 4/3, 17/11, 3/2, 4/3, 6/4, 8/5, 10/7, 4/3, 730/456, 292/183, 79/50, 88/55

**Marlin 336** (.30-30, 9 damage, headshot x1.8)  
10 m: 2/1, 8/5, 2/1, 2/2, 3/2, 4/2, 5/3, 2/1, 336/187, 135/75, 37/21, 41/23  
50 m: 2/2, 9/5, 2/1, 3/2, 3/2, 4/3, 6/3, 2/2, 373/207, 149/83, 41/23, 45/25  
100 m: 3/2, 10/6, 2/1, 3/2, 4/2, 5/3, 6/4, 3/2, 427/237, 171/95, 47/26, 52/29

**Marlin 39A** (.22 LR, 3.6 damage, headshot x2)  
10 m: 5/3, 20/10, 4/2, 5/3, 7/4, 9/5, 12/6, 5/3, 848/424, 339/170, 92/46, 102/51  
50 m: 5/3, 22/11, 4/2, 6/3, 8/4, 10/5, 14/7, 5/3, 959/480, 384/192, 104/52, 116/58  
100 m: 6/3, 25/13, 5/3, 6/3, 9/5, 11/6, 15/8, 6/3, 999+/538, 430/215, 117/59, 129/65

**MG 42** (7.92x57mm Mauser, 9.5 damage, headshot x1.4)  
10 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 313/224, 125/90, 34/25, 38/27  
50 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 325/232, 130/93, 35/25, 39/28  
100 m: 2/2, 8/6, 2/1, 2/2, 3/2, 4/3, 5/4, 2/2, 340/243, 136/97, 37/27, 41/30

**Winchester Model 70** (.30-06, 17 damage, headshot x2.4)  
10 m: 1/1, 4/2, 1/1, 1/1, 2/1, 2/1, 3/1, 1/1, 175/73, 70/30, 19/8, 21/9  
50 m: 1/1, 5/2, 1/1, 1/1, 2/1, 2/1, 3/2, 1/1, 183/77, 74/31, 20/9, 22/10  
100 m: 1/1, 5/2, 1/1, 2/1, 2/1, 2/1, 3/2, 1/1, 193/81, 78/33, 21/9, 24/10

**Mosin-Nagant M91/30** (7.62x54mmR, 16.3 damage, headshot x2.2)  
10 m: 1/1, 5/2, 1/1, 1/1, 2/1, 2/1, 3/2, 1/1, 183/84, 74/34, 20/9, 22/10  
50 m: 1/1, 5/2, 1/1, 2/1, 2/1, 2/1, 3/2, 1/1, 193/88, 78/36, 21/10, 24/11  
100 m: 2/1, 5/3, 1/1, 2/1, 2/1, 3/1, 3/2, 2/1, 207/94, 83/38, 23/11, 25/12

**MP40** (9mm, 5.1 damage, headshot x1.5)  
10 m: 4/3, 14/9, 3/2, 4/3, 5/3, 7/5, 9/6, 4/3, 595/397, 238/159, 65/43, 72/48  
50 m: 4/3, 15/10, 3/2, 4/3, 5/4, 7/5, 10/7, 4/3, 662/442, 265/177, 72/48, 80/53  
100 m: 4/3, 17/11, 3/2, 4/3, 6/4, 8/5, 10/7, 4/3, 734/489, 294/196, 80/53, 88/59

**MP5** (9mm, 5 damage, headshot x1.5)  
10 m: 4/3, 14/10, 3/2, 4/3, 5/4, 7/5, 9/6, 4/3, 607/405, 243/162, 66/44, 73/49  
50 m: 4/3, 16/11, 3/2, 4/3, 6/4, 7/5, 10/7, 4/3, 674/449, 270/180, 73/49, 81/54  
100 m: 4/3, 17/12, 4/3, 5/3, 6/4, 8/6, 11/7, 4/3, 744/496, 298/199, 81/54, 90/60

**PPSh-41** (7.62x25 Tokarev, 5.9 damage, headshot x1.5)  
10 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 8/5, 3/2, 520/347, 208/139, 57/38, 63/42  
50 m: 4/3, 14/10, 3/2, 4/3, 5/4, 7/5, 9/6, 4/3, 615/410, 246/164, 67/45, 74/50  
100 m: 4/3, 17/12, 4/3, 5/3, 6/4, 8/6, 11/7, 4/3, 741/494, 297/198, 80/54, 89/60

**Remington 870** (12 gauge, 3.5 damage x 9 pellets, headshot x1.3)  
10 m: 1/1, 3/3, 1/1, 1/1, 1/1, 2/1, 2/2, 1/1, 119/92, 48/37, 13/10, 15/11  
50 m: 1/3, 4/6, 3/10, 4/13, 6/18, 8/24, 10/32, 4/12, 161/291, 65/104, 76/252, 23/70  
100 m: 5/16, 8/30, 15/49, 20/65, 27/89, 37/122, 49/162, 19/61, 482/999+, 83/529, 385/999+, 116/357

**Sawn-Off Winchester 21** (12 gauge, 3.5 damage x 9 pellets, headshot x1.3)  
10 m: 1/1, 3/3, 1/1, 1/2, 1/2, 2/3, 2/3, 1/2, 119/92, 48/37, 13/23, 15/11  
50 m: 3/9, 5/18, 9/29, 12/38, 16/52, 22/71, 29/95, 11/36, 281/863, 64/308, 224/748, 68/208  
100 m: 15/45, 21/88, 44/144, 58/192, 80/264, 108/360, 144/480, 54/180, 999+/999+, 82/999+, 999+/999+, 344/999+

**SCAR-H** (7.62x51, 9.5 damage, headshot x1.6)  
10 m: 2/1, 8/5, 2/1, 2/2, 3/2, 4/2, 5/3, 2/1, 314/196, 126/79, 34/22, 38/24  
50 m: 2/2, 8/5, 2/1, 2/2, 3/2, 4/3, 5/3, 2/2, 329/206, 132/83, 36/23, 40/25  
100 m: 2/2, 8/5, 2/1, 2/2, 3/2, 4/3, 5/3, 2/2, 349/218, 140/88, 38/24, 42/27

**Lee-Enfield SMLE Mk III*** (.303 British, 15 damage, headshot x2.2)  
10 m: 2/1, 5/3, 1/1, 2/1, 2/1, 3/1, 3/2, 2/1, 199/91, 80/37, 22/10, 24/11  
50 m: 2/1, 5/3, 1/1, 2/1, 2/1, 3/1, 3/2, 2/1, 207/94, 83/38, 23/11, 25/12  
100 m: 2/1, 5/3, 1/1, 2/1, 2/1, 3/2, 3/2, 2/1, 219/100, 88/40, 24/11, 27/12

**SPAS-12** (12 gauge, 3.2 damage x 9 pellets, headshot x1.3)  
10 m: 1/1, 3/3, 1/1, 1/1, 1/2, 2/2, 2/2, 1/1, 131/101, 53/41, 15/15, 16/13  
50 m: 2/6, 4/12, 6/19, 8/25, 11/35, 14/47, 19/62, 7/24, 185/568, 71/203, 148/493, 45/137  
100 m: 10/30, 14/59, 29/95, 38/127, 53/175, 72/238, 95/317, 36/119, 943/999+, 91/999+, 753/999+, 227/699

**SVD Dragunov** (7.62x54mmR, 10.4 damage, headshot x2.2)  
10 m: 2/1, 7/3, 2/1, 2/1, 3/1, 3/2, 4/2, 2/1, 287/131, 115/53, 31/15, 35/16  
50 m: 2/1, 7/4, 2/1, 2/1, 3/2, 4/2, 5/2, 2/1, 303/138, 121/55, 33/15, 37/17  
100 m: 2/1, 8/4, 2/1, 2/1, 3/2, 4/2, 5/3, 2/1, 324/148, 130/59, 35/16, 39/18

**S&W .357 Magnum** (.357 Magnum, 7.8 damage, headshot x1.7)  
10 m: 2/2, 9/6, 2/1, 3/2, 3/2, 4/3, 6/4, 2/2, 387/228, 155/91, 42/25, 47/28  
50 m: 3/2, 10/6, 2/2, 3/2, 4/2, 5/3, 6/4, 3/2, 424/249, 170/100, 46/27, 51/30  
100 m: 3/2, 11/7, 2/2, 3/2, 4/3, 5/3, 7/4, 3/2, 465/274, 186/110, 51/30, 56/33

**Thompson M1928A1** (.45 ACP, 6 damage, headshot x1.5)  
10 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 7/5, 3/2, 497/331, 199/133, 54/36, 60/40  
50 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 8/5, 3/2, 519/346, 208/139, 57/38, 63/42  
100 m: 3/2, 13/9, 3/2, 3/2, 5/3, 6/4, 8/5, 3/2, 547/365, 219/146, 60/40, 66/44

**TT-33** (7.62x25 Tokarev, 5 damage, headshot x1.6)  
10 m: 4/2, 14/9, 3/2, 4/3, 5/3, 7/4, 9/6, 4/2, 614/384, 246/154, 67/42, 74/46  
50 m: 4/3, 17/11, 3/2, 4/3, 6/4, 8/5, 10/7, 4/3, 718/449, 287/180, 78/49, 87/54  
100 m: 5/3, 19/12, 4/3, 5/3, 7/4, 9/6, 12/8, 5/3, 838/524, 336/210, 91/57, 101/63

**UMP45** (.45 ACP, 5.8 damage, headshot x1.5)  
10 m: 3/2, 12/8, 3/2, 3/2, 4/3, 6/4, 7/5, 3/2, 513/342, 206/137, 56/37, 62/42  
50 m: 3/2, 13/9, 3/2, 3/2, 5/3, 6/4, 8/5, 3/2, 536/357, 215/143, 58/39, 65/43  
100 m: 3/2, 13/9, 3/2, 4/3, 5/3, 6/4, 8/6, 3/2, 564/376, 226/151, 61/41, 68/46

**Winchester Model 21** (12 gauge, 3.5 damage x 9 pellets, headshot x1.3)  
10 m: 1/1, 3/3, 1/1, 1/1, 1/1, 2/1, 2/2, 1/1, 120/92, 48/37, 13/10, 15/12  
50 m: 1/3, 4/5, 3/8, 3/10, 5/14, 6/19, 8/25, 3/10, 165/223, 66/80, 58/194, 20/54  
100 m: 4/12, 6/23, 12/38, 15/50, 21/69, 28/94, 38/125, 14/47, 371/999+, 85/407, 296/988, 90/275

**Notes**  
Hits are whole bullets from one gun with no attachments and the standard load: armor-piercing, hollow-point, match and buck-4 rounds change the numbers (see the ammunition page). A bullet that passes through one target keeps its remaining energy for the next. These figures are generated from the game data, so they follow any change to the guns or loads. Server owners can scale everything with GlobalDamageMult, PlayerDamageMult and BossDamageMult.

See also: Ballistics and loads, Ammunition and armor, Server settings.

## Ballistics and loads

**Real loads**  
Every round is modelled on a real cartridge: the real bullet weight, muzzle velocity, ballistic coefficient (BC) and powder charge. The tables below list the load, its bullet weight in grains, the muzzle velocity from the test barrel, the muzzle energy, the drag model and BC, and the bullet **drop below the line of the bore** at 100 / 200 / 300 m, computed with the same point-mass physics as the game (sea-level air, no wind). A gun with a shorter or longer barrel than the test barrel shoots slower or faster.

The BC says how well a bullet keeps its speed against air drag (higher is better). Two drag shapes are used: G1 (flat-base) and G7 (boat-tail, long-range bullets). Calibers: 9mm, .45 ACP, .50 AE, 5.56x45, 7.62x39, 7.62x51, 12 gauge, .50 BMG, .30-30, .30-06, .357 Magnum, .303 British, 7.62x25 Tokarev, 7.62x54mmR, 7.92x57mm Mauser, .22 LR and 40x46mm (M576 buckshot).

**9mm** (test barrel 102 mm)  
**124 gr FMJ**: 124 gr, 351 m/s, 494 J, BC 0.150 G1; drop 46 cm / 2.0 m / 5.1 m  
**124 gr JHP**: 124 gr, 351 m/s, 494 J, BC 0.134 G1; drop 46 cm / 2.1 m / 5.2 m  
**5.2 g steel-core AP (7N21)**: 80.2 gr, 460 m/s, 550 J, BC 0.140 G1; drop 29 cm / 1.4 m / 3.7 m  
**147 gr FMJ subsonic**: 147 gr, 305 m/s, 443 J, BC 0.157 G1; drop 58 cm / 2.5 m / 6.1 m  
**124 gr FMJ, black powder**: 124 gr, 298 m/s, 357 J, BC 0.150 G1; drop 60 cm / 2.6 m / 6.4 m (black powder)

**.45 ACP** (test barrel 127 mm)  
**230 gr FMJ**: 230 gr, 271 m/s, 548 J, BC 0.190 G1; drop 71 cm / 3.0 m / 7.1 m  
**230 gr JHP**: 230 gr, 271 m/s, 548 J, BC 0.190 G1; drop 71 cm / 3.0 m / 7.1 m  
**230 gr FMJ +P**: 230 gr, 290 m/s, 625 J, BC 0.190 G1; drop 62 cm / 2.7 m / 6.4 m  
**230 gr FMJ, black powder**: 230 gr, 231 m/s, 396 J, BC 0.190 G1; drop 97 cm / 4.1 m / 9.7 m (black powder)

**.50 AE** (test barrel 152 mm)  
**300 gr FMJ**: 300 gr, 482 m/s, 2254 J, BC 0.157 G1; drop 26 cm / 1.3 m / 3.3 m  
**300 gr JHP**: 300 gr, 450 m/s, 1965 J, BC 0.120 G1; drop 31 cm / 1.5 m / 4.1 m  
**300 gr steel-core AP (stand-in)**: 300 gr, 412 m/s, 1646 J, BC 0.157 G1; drop 35 cm / 1.6 m / 4.1 m (stand-in)  
**300 gr FMJ, black powder**: 300 gr, 409 m/s, 1629 J, BC 0.157 G1; drop 35 cm / 1.6 m / 4.1 m (black powder)

**5.56x45mm** (test barrel 508 mm)  
**62 gr M855 FMJ-SS**: 62 gr, 921 m/s, 1702 J, BC 0.344 G1; drop 6 cm / 27 cm / 65 cm  
**55 gr M193 FMJ**: 55 gr, 965 m/s, 1658 J, BC 0.243 G1; drop 6 cm / 26 cm / 66 cm  
**77 gr OTM (Mk 262)**: 77 gr, 799 m/s, 1591 J, BC 0.188 G7; drop 8 cm / 36 cm / 86 cm  
**55 gr BTHP**: 55 gr, 951 m/s, 1611 J, BC 0.250 G1; drop 6 cm / 27 cm / 67 cm  
**52 gr M995 AP**: 52 gr, 1030 m/s, 1787 J, BC 0.260 G1; drop 5 cm / 22 cm / 56 cm  
**55 gr incendiary (stand-in)**: 55 gr, 965 m/s, 1658 J, BC 0.243 G1; drop 6 cm / 26 cm / 66 cm (stand-in)  
**62 gr M855 FMJ-SS, black powder**: 62 gr, 644 m/s, 834 J, BC 0.344 G1; drop 13 cm / 56 cm / 1.4 m (black powder)

**7.62x39mm** (test barrel 415 mm)  
**123 gr FMJ steel-cased (M43)**: 123 gr, 710 m/s, 2009 J, BC 0.286 G1; drop 11 cm / 48 cm / 1.2 m  
**124 gr FMJ brass-cased**: 124 gr, 714 m/s, 2047 J, BC 0.286 G1; drop 11 cm / 47 cm / 1.2 m  
**123 gr JHP/SP brass-cased**: 123 gr, 692 m/s, 1909 J, BC 0.297 G1; drop 11 cm / 50 cm / 1.3 m  
**123 gr steel-core AP (BP)**: 123 gr, 710 m/s, 2009 J, BC 0.280 G1; drop 11 cm / 48 cm / 1.2 m  
**122 gr API-T (BZT)**: 122 gr, 710 m/s, 1993 J, BC 0.270 G1; drop 11 cm / 48 cm / 1.2 m  
**124 gr FMJ brass-cased, black powder**: 124 gr, 500 m/s, 1003 J, BC 0.286 G1; drop 22 cm / 98 cm / 2.5 m (black powder)

**7.62x51mm** (test barrel 610 mm)  
**147 gr M80 FMJ**: 147 gr, 838 m/s, 3346 J, BC 0.398 G1; drop 7 cm / 32 cm / 77 cm  
**175 gr M118LR OTM**: 175 gr, 793 m/s, 3561 J, BC 0.250 G7; drop 8 cm / 35 cm / 83 cm  
**168 gr BTHP**: 168 gr, 808 m/s, 3551 J, BC 0.224 G7; drop 8 cm / 34 cm / 81 cm  
**128 gr M993 AP**: 128 gr, 930 m/s, 3587 J, BC 0.419 G1; drop 6 cm / 26 cm / 61 cm  
**147 gr incendiary (stand-in)**: 147 gr, 838 m/s, 3346 J, BC 0.398 G1; drop 7 cm / 32 cm / 77 cm (stand-in)  
**147 gr M80 FMJ, black powder**: 147 gr, 587 m/s, 1639 J, BC 0.398 G1; drop 15 cm / 66 cm / 1.6 m (black powder)

**12 gauge** (test barrel 762 mm)  
**00 buckshot, 9 x .33 in**: 486 gr total (9 pellets of 54 gr), 404 m/s, 2569 J, pellet BC 0.038 G1; drop 53 cm / 3.0 m / 9.7 m  
**#4 buckshot, 27 x .24 in**: 547 gr total (27 pellets of 20.3 gr), 404 m/s, 2891 J, pellet BC 0.027 G1; drop 61 cm / 4.0 m / 15.7 m  
**1 oz Foster slug**: 437.5 gr, 491 m/s, 3413 J, BC 0.110 G1; drop 27 cm / 1.4 m / 3.8 m  
**Dragon's breath (stand-in)**: 250 gr total (12 pellets of 20.8 gr), 381 m/s, 1176 J, pellet BC 0.028 G1; drop 64 cm / 4.1 m / 15.4 m (stand-in)  
**#7.5 birdshot, 1 1/8 oz (394 pellets)**: 492.2 gr total (24 pellets of 20.5 gr), 366 m/s, 2134 J, pellet BC 0.011 G1; drop 1.4 m / 30.2 m  
**00 buckshot, 9 x .33 in, black powder**: 486 gr total (9 pellets of 54 gr), 364 m/s, 2081 J, pellet BC 0.038 G1; drop 59 cm / 3.3 m / 10.5 m (black powder)

**.50 BMG** (test barrel 1143 mm)  
**661 gr M33 ball**: 661 gr, 887 m/s, 16849 J, BC 0.350 G7; drop 6 cm / 27 cm / 63 cm  
**707 gr M2 AP**: 707 gr, 857 m/s, 16804 J, BC 0.374 G7; drop 7 cm / 29 cm / 67 cm  
**619 gr M20 APIT**: 619 gr, 893 m/s, 15997 J, BC 0.328 G7; drop 6 cm / 27 cm / 62 cm  
**661 gr M33 ball, black powder**: 661 gr, 621 m/s, 8256 J, BC 0.350 G7; drop 13 cm / 55 cm / 1.3 m (black powder)

**.30-30 Winchester** (test barrel 610 mm)  
**150 gr RN InterLock (soft point)**: 150 gr, 729 m/s, 2579 J, BC 0.190 G1; drop 11 cm / 51 cm / 1.4 m  
**160 gr FTX LEVERevolution**: 160 gr, 732 m/s, 2774 J, BC 0.337 G1; drop 10 cm / 43 cm / 1.1 m  
**150 gr RN InterLock (soft point), black powder**: 150 gr, 510 m/s, 1264 J, BC 0.190 G1; drop 22 cm / 1.1 m / 2.8 m (black powder)

**.30-06 Springfield** (test barrel 610 mm)  
**150 gr M2 ball**: 150 gr, 835 m/s, 3390 J, BC 0.420 G1; drop 7 cm / 32 cm / 77 cm  
**165.7 gr M2 AP**: 165.7 gr, 828 m/s, 3676 J, BC 0.400 G1; drop 8 cm / 33 cm / 79 cm  
**180 gr Power-Shok soft point**: 180 gr, 823 m/s, 3950 J, BC 0.385 G1; drop 8 cm / 33 cm / 81 cm  
**150 gr M2 ball, black powder**: 150 gr, 585 m/s, 1661 J, BC 0.420 G1; drop 15 cm / 66 cm / 1.6 m (black powder)

**.357 Magnum** (test barrel 102 mm)  
**158 gr JSP**: 158 gr, 378 m/s, 731 J, BC 0.200 G1; drop 39 cm / 1.7 m / 4.3 m  
**125 gr JHP**: 125 gr, 439 m/s, 780 J, BC 0.130 G1; drop 32 cm / 1.6 m / 4.1 m  
**158 gr LRN .38 Special**: 158 gr, 235 m/s, 282 J, BC 0.196 G1; drop 94 cm / 3.9 m / 9.3 m  
**158 gr JSP, black powder**: 158 gr, 321 m/s, 528 J, BC 0.200 G1; drop 52 cm / 2.2 m / 5.3 m (black powder)

**.303 British** (test barrel 640 mm)  
**174 gr Mk VII ball**: 174 gr, 744 m/s, 3118 J, BC 0.450 G1; drop 9 cm / 40 cm / 96 cm  
**174 gr W Mk I armour-piercing**: 174 gr, 762 m/s, 3273 J, BC 0.440 G1; drop 9 cm / 38 cm / 92 cm  
**180 gr Power-Shok soft point**: 180 gr, 750 m/s, 3279 J, BC 0.328 G1; drop 9 cm / 41 cm / 1.0 m  
**174 gr Mk VII ball, black powder**: 174 gr, 521 m/s, 1528 J, BC 0.450 G1; drop 19 cm / 83 cm / 2.0 m (black powder)

**7.62x25mm Tokarev** (test barrel 269 mm)  
**85 gr Type P ball**: 85.5 gr, 490 m/s, 665 J, BC 0.129 G1; drop 26 cm / 1.3 m / 3.5 m  
**85 gr Pst steel core**: 85.5 gr, 485 m/s, 651 J, BC 0.130 G1; drop 27 cm / 1.3 m / 3.6 m  
**85 gr Type P ball, black powder**: 85.5 gr, 417 m/s, 481 J, BC 0.129 G1; drop 35 cm / 1.7 m / 4.3 m (black powder)

**7.62x54mmR** (test barrel 730 mm)  
**148 gr L light ball**: 148 gr, 865 m/s, 3588 J, BC 0.338 G1; drop 7 cm / 31 cm / 75 cm  
**145 gr 7N13 steel-core AP**: 145 gr, 828 m/s, 3221 J, BC 0.370 G1; drop 8 cm / 33 cm / 80 cm  
**160 gr B-32 API**: 160 gr, 809 m/s, 3393 J, BC 0.390 G1; drop 8 cm / 34 cm / 83 cm  
**152 gr 7N1 sniper**: 152 gr, 854 m/s, 3590 J, BC 0.402 G1; drop 7 cm / 31 cm / 74 cm  
**180 gr S&B soft point**: 180 gr, 800 m/s, 3733 J, BC 0.305 G1; drop 8 cm / 37 cm / 91 cm  
**148 gr L light ball, black powder**: 148 gr, 606 m/s, 1758 J, BC 0.338 G1; drop 15 cm / 64 cm / 1.6 m (black powder)

**7.92x57mm Mauser** (test barrel 600 mm)  
**198 gr s.S. ball**: 198 gr, 760 m/s, 3704 J, BC 0.520 G1; drop 9 cm / 38 cm / 90 cm  
**183 gr S.m.K. armour-piercing**: 183 gr, 785 m/s, 3653 J, BC 0.470 G1; drop 8 cm / 36 cm / 85 cm  
**170 gr Power-Shok soft point**: 170 gr, 686 m/s, 2590 J, BC 0.354 G1; drop 11 cm / 49 cm / 1.2 m  
**198 gr s.S. ball, black powder**: 198 gr, 532 m/s, 1815 J, BC 0.520 G1; drop 18 cm / 78 cm / 1.9 m (black powder)

**.22 LR** (test barrel 610 mm)  
**40 gr plated RN (Mini-Mag)**: 40 gr, 376 m/s, 184 J, BC 0.130 G1; drop 42 cm / 1.9 m / 4.9 m  
**36 gr plated HP (Mini-Mag HP)**: 36 gr, 384 m/s, 172 J, BC 0.125 G1; drop 41 cm / 1.9 m / 4.8 m  
**40 gr lead HP subsonic**: 40 gr, 320 m/s, 133 J, BC 0.120 G1; drop 55 cm / 2.4 m / 6.1 m  
**40 gr lead round nose, black powder**: 40 gr, 320 m/s, 133 J, BC 0.130 G1; drop 54 cm / 2.4 m / 5.9 m (black powder)

**40x46mm** (M79 and M203, test barrel 356 mm)  
**20 x 1.2 g pellets (M576)**: 370 gr total (20 pellets of 18.5 gr), 269 m/s, 867 J, pellet BC 0.026 G1; drop 1.0 m / 6.6 m / 26.8 m (buckshot is always aimed for 25 m, not the leaf range)

**Sources and stand-ins**  
Weights and velocities come from manufacturer data (Federal, Hornady, Sierra, Barrett, Lake City), military data (TM 43-0001-27 and public reference data) and published reloading manuals. Loads marked stand-in have no real counterpart (for example a 5.56 incendiary, or the dragon’s breath shell) and are modelled on the nearest real round. Some ballistic coefficients are estimates. The full list, with a source per load, is the file config/ballistics/loads.json of the mod.

Reloading these loads yourself: see Handloading. The ammunition types and armor tiers are explained on Ammunition and armor.

## Handloading

Cases wear. A case you recover, or a new one from a die, is **once-fired**; every reload and shot moves it, on average, towards **worn** and then **tired**, and a tired case is eventually scrap. Each tier is its own item, so cases of the same wear stack together. Reload recipes take cases of one tier and give rounds that remember it, so the case you recover from them is one tier older. The worse the case, the more of a batch splits at the press and is thrown away (the yield drops). Case life differs by caliber: pistol brass lasts about 10 reloads, rifle brass about 5, hardy .50 BMG brass 10, shotgun hulls only 4. Reloads per tier, then the share that splits at the press (once-fired / worn / tired):  
**9mm**: about 10 reloads; once-fired 3, worn 4, tired 3; 3% / 8% / 20% split at the press  
**.45 ACP**: about 10 reloads; once-fired 3, worn 4, tired 3; 3% / 8% / 20% split at the press  
**.50 AE**: about 8 reloads; once-fired 2, worn 3, tired 3; 4% / 10% / 22% split at the press  
**5.56x45mm**: about 5 reloads; once-fired 2, worn 2, tired 1; 5% / 12% / 28% split at the press  
**7.62x39mm**: about 5 reloads; once-fired 2, worn 2, tired 1; 5% / 12% / 28% split at the press  
**7.62x51mm**: about 6 reloads; once-fired 2, worn 2, tired 2; 4% / 10% / 25% split at the press  
**12 gauge**: about 4 reloads; once-fired 1, worn 2, tired 1; 6% / 15% / 35% split at the press  
**.50 BMG**: about 10 reloads; once-fired 3, worn 4, tired 3; 3% / 8% / 18% split at the press  
**.30-30**: about 6 reloads; once-fired 2, worn 2, tired 2; 4% / 10% / 25% split at the press  
**.30-06**: about 6 reloads; once-fired 2, worn 2, tired 2; 4% / 10% / 25% split at the press  
**.357 Magnum**: about 10 reloads; once-fired 3, worn 4, tired 3; 3% / 8% / 20% split at the press  
**.38 Special**: about 12 reloads; once-fired 4, worn 5, tired 3; 2% / 6% / 18% split at the press  
**.303 British**: about 4 reloads; once-fired 1, worn 2, tired 1; 5% / 12% / 28% split at the press  
**7.62x25mm Tokarev**: about 6 reloads; once-fired 2, worn 2, tired 2; 4% / 10% / 24% split at the press  
**7.62x54mmR**: about 5 reloads; once-fired 2, worn 2, tired 1; 5% / 12% / 28% split at the press  
**7.92x57mm Mauser**: about 6 reloads; once-fired 2, worn 2, tired 2; 4% / 10% / 25% split at the press

**New cases: the case dies**  
Smith a case die on the anvil from an iron, meteoric iron or steel ingot (one die per caliber; the .357 die also draws the shorter .38 Special case). Put the die and brass in the grid: the die stays and wears by one point per batch (300 batches). The brass follows the real weight of each case, about 80 % of the metal ends up in the cases, so rifle and .50 BMG brass is expensive:  
9mm die: a brass ingot = 40 9mm cases (about 60 grains of brass each)  
.45 ACP die: a brass ingot = 26 .45 ACP cases (about 90 grains of brass each)  
.50 AE die: a brass ingot = 14 .50 AE cases (about 165 grains of brass each)  
5.56x45 die: a brass ingot = 25 5.56x45 cases (about 95 grains of brass each)  
7.62x39 die: a brass ingot = 21 7.62x39 cases (about 110 grains of brass each)  
7.62x51 die: a brass ingot = 14 7.62x51 cases (about 170 grains of brass each)  
.50 BMG die: 4 brass ingots = 11 .50 BMG cases (about 850 grains of brass each)  
.30-30 die: a brass ingot = 20 .30-30 cases (about 120 grains of brass each)  
.30-06 die: a brass ingot = 12 .30-06 cases (about 195 grains of brass each)  
.357 Magnum die: a brass ingot = 30 .357 Magnum cases (about 80 grains of brass each)  
.357 die: a brass ingot = 34 .38 Special cases (about 70 grains of brass each)  
.303 British die: a brass ingot = 12 .303 British cases (about 185 grains of brass each)  
7.62x25 Tokarev die: a brass ingot = 33 7.62x25 Tokarev cases (about 72 grains of brass each)  
7.62x54mmR die: a brass ingot = 12 7.62x54mmR cases (about 190 grains of brass each)  
7.92x57mm Mauser die: a brass ingot = 12 7.92x57mm Mauser cases (about 190 grains of brass each)  
12 gauge hull die: 2 brass bits and 1 parchment = 8 hulls (about 30 grains of brass each)  
New cases are once-fired cases: load them with the recipes below.

**Steel-cased 7.62x39**  
Military 7.62x39 ammunition is loaded in steel cases with Berdan primers: two flash holes and no removable primer, so the case cannot be depinned and reloaded. It leaves scrap, not a case. The 7.62x39 case die draws its steel case from an iron or steel ingot and loads the round in the same craft: 21 rounds of M43 ball (or AP / API) per ingot with 21 large rifle primers, 5 blasting powder, lead and jacket bits. The brass-cased, Boxer-primed 7.62x39 FMJ and the hollow point can be reloaded.

**Tools**  
Crude Reloading Press (copper age): three copper or bronze ingots, a stick and three planks, no anvil work. It loads **5 rounds** per craft (**10** for 9mm, .45 ACP, .50 AE, .357 and .38 Special), crushes about one case in 10 on top of the normal splits (the recipe simply takes more cases: once-fired / worn / tired), and lasts about 25 crafts:  
**9mm**: 11 / 12 / 14 cases for 10 rounds  
**.45 ACP**: 11 / 12 / 14 cases for 10 rounds  
**.50 AE**: 12 / 12 / 14 cases for 10 rounds  
**5.56x45mm**: 6 / 6 / 8 cases for 5 rounds  
**7.62x39mm**: 6 / 6 / 8 cases for 5 rounds  
**7.62x51mm**: 6 / 6 / 7 cases for 5 rounds  
**12 gauge**: 6 / 7 / 9 cases for 5 rounds  
**.50 BMG**: 6 / 6 / 7 cases for 5 rounds  
**.30-30**: 6 / 6 / 7 cases for 5 rounds  
**.30-06**: 6 / 6 / 7 cases for 5 rounds  
**.357 Magnum**: 11 / 12 / 14 cases for 10 rounds  
**.303 British**: 6 / 6 / 8 cases for 5 rounds  
**7.62x25mm Tokarev**: 12 / 12 / 15 cases for 10 rounds  
**7.62x54mmR**: 6 / 6 / 8 cases for 5 rounds  
**7.92x57mm Mauser**: 6 / 6 / 7 cases for 5 rounds  
Reloading Press (iron age): three iron (or steel) ingots, a firing mechanism and three planks; a full batch per craft (400 crafts). Bullet Mould: two copper, brass or iron ingots and two sticks. All of them are tools: every recipe wears them by one point, and they stay in the grid.

**Primers**  
Priming compound: cinnabar ore, saltpeter and sulfur powder make 4. Without cinnabar, two saltpeter, two sulfur powder and charcoal make 2. A primer is a metal cup charged with the compound. There are six sizes, each for its own cases (as in real life, they are not interchangeable):  
Small Pistol Primers: 16 from one bit (copper or brass) and compound. The small pistol size: 9mm.  
Small Rifle Primers: 16 from two bits (copper or brass) and compound. The small rifle size has a thicker cup than the pistol primer, for rifle pressures: 5.56x45mm.  
Large Pistol Primers: 12 from one bit (copper or brass) and compound. The large pistol size: .45 ACP and .50 AE.  
Large Rifle Primers: 12 from two bits (copper or brass) and compound. The large rifle size, with a thick cup and a bigger charge: 7.62x39mm and 7.62x51mm.  
Shotshell Primers: 8 from one bit (brass) and compound. The 209 shotshell primer, a brass cup with a big flash charge: 12 gauge.  
.50 BMG Primers: 6 from two bits (brass) and compound. The .50 BMG primer, the biggest of all.

**Powder: blasting powder and black powder**  
Every load uses its real powder charge from reloading manuals, in grains. One blasting powder stands for **100 grains** (6.5 g); a batch needs its total charge, rounded to whole units. That is why a .50 BMG round (about 225 grains) takes about fifty times the powder of a 9mm round (about 4 grains). Bullets are cast and swaged from metal bits: one bit stands for **150 grains** of metal (a chisel splits an ingot into 20), so lead follows the bullet weight, jackets need copper or brass bits, and AP cores need steel bits.  
Black powder: 3 saltpeter, 1 sulfur powder and 1 charcoal make 4, with no coal needed. It takes the place of blasting powder one for one and makes the black powder round of the caliber: pistol calibers about 15 % slower (about 0.82 times the damage of the standard round), rifle calibers 30 % slower (about 0.65 times), 12 gauge 10 % slower, and a thick cloud of smoke at every shot. Blasting powder stays the full-power powder.  
The powder charges are typical mid-range figures from published manuals for the named powder; in the game they are a measure of cost, not load advice.

**Melting brass**  
Tired cases and spent .22 LR cases melt down to brass in a crucible (brass melts at 920 °C: a charcoal fire is hot enough). You never get back more brass than drawing the cases cost: about 90 % of the metal in the cases comes back, and a die only puts about 80 % of an ingot into its cases. Cases per ingot of brass (mix them with brass bits or nuggets to fill the mould):  
tired 9mm cases: 56 per ingot  
tired .45 ACP cases: 38 per ingot  
tired .50 AE cases: 21 per ingot  
tired 5.56x45 cases: 36 per ingot  
tired 7.62x39 cases: 31 per ingot  
tired 7.62x51 cases: 20 per ingot  
tired .50 BMG cases: 4 per ingot  
tired .30-30 cases: 28 per ingot  
tired .30-06 cases: 18 per ingot  
tired .357 Magnum cases: 42 per ingot  
tired .38 Special cases: 48 per ingot  
tired .303 British cases: 19 per ingot  
tired 7.62x25 Tokarev cases: 47 per ingot  
tired 7.62x54mmR cases: 18 per ingot  
tired 7.92x57mm Mauser cases: 18 per ingot  
spent .22 LR cases: 334 per ingot

**Recipes**  
Layout: the cases, primers and the press (top row), powder, lead bits and the mould (middle row), and the bullet row (jacket, core, wad or sulfur) at the bottom; the bullet row differs per load, and black powder rounds have black powder in the powder cell. The figures below are for once-fired cases in the iron press; worn and tired cases give fewer rounds, and the crude press always gives 5 (10 for pistol calibers):

**9mm** (30 9mm cases per batch)  
**124 gr FMJ**: 3.7 gr Hodgdon Titegroup = 1 blasting powder, 29 small pistol primers, 21 lead bits, 4 copper or brass bits  
**124 gr JHP**: 3.7 gr Hodgdon Titegroup = 1 blasting powder, 29 small pistol primers, 21 lead bits, 4 copper or brass bits  
**5.2 g steel-core AP (7N21)**: 4 gr factory ball powder = 1 blasting powder, 29 small pistol primers, 4 lead bits, 5 copper or brass bits, 8 steel bits  
**147 gr FMJ subsonic**: 3.8 gr Alliant Power Pistol = 1 blasting powder, 29 small pistol primers, 25 lead bits, 5 copper or brass bits  
**124 gr FMJ, black powder**: 3.7 gr black powder = 1 black powder, 29 small pistol primers, 21 lead bits, 4 copper or brass bits

**.45 ACP** (20 .45 ACP cases per batch)  
**230 gr FMJ**: 4.2 gr Hodgdon Titegroup = 1 blasting powder, 19 large pistol primers, 25 lead bits, 5 copper or brass bits  
**230 gr JHP**: 4.2 gr Hodgdon Titegroup = 1 blasting powder, 19 large pistol primers, 25 lead bits, 5 copper or brass bits  
**230 gr FMJ +P**: 7.2 gr Alliant Power Pistol = 1 blasting powder, 19 large pistol primers, 25 lead bits, 5 copper or brass bits  
**230 gr FMJ, black powder**: 4.2 gr black powder = 1 black powder, 19 large pistol primers, 25 lead bits, 5 copper or brass bits

**.50 AE** (20 .50 AE cases per batch)  
**300 gr FMJ**: 34 gr Hodgdon H110 / Winchester 296 = 6 blasting powder, 19 large pistol primers, 33 lead bits, 6 copper or brass bits  
**300 gr JHP**: 34 gr Hodgdon H110 / Winchester 296 = 6 blasting powder, 19 large pistol primers, 33 lead bits, 6 copper or brass bits  
**300 gr steel-core AP (stand-in)**: 33 gr Hodgdon H110 / Winchester 296 = 6 blasting powder, 19 large pistol primers, 13 lead bits, 7 copper or brass bits, 19 steel bits  
**300 gr FMJ, black powder**: 34 gr black powder = 6 black powder, 19 large pistol primers, 33 lead bits, 6 copper or brass bits

**5.56x45mm** (20 5.56x45 cases per batch)  
**62 gr M855 FMJ-SS**: 24 gr Hodgdon H335 = 5 blasting powder, 19 small rifle primers, 4 lead bits, 3 copper or brass bits  
**55 gr M193 FMJ**: 24 gr Hodgdon H335 = 5 blasting powder, 19 small rifle primers, 6 lead bits, 2 copper or brass bits  
**77 gr OTM (Mk 262)**: 23 gr Hodgdon Varget = 4 blasting powder, 19 small rifle primers, 9 lead bits, 2 copper or brass bits  
**55 gr BTHP**: 24 gr Hodgdon H335 = 5 blasting powder, 19 small rifle primers, 6 lead bits, 2 copper or brass bits  
**52 gr M995 AP**: 26 gr factory ball powder = 5 blasting powder, 19 small rifle primers, 1 lead bits, 2 copper or brass bits, 5 steel bits  
**55 gr incendiary (stand-in)**: 24 gr Hodgdon H335 = 5 blasting powder, 19 small rifle primers, 4 lead bits, 2 copper or brass bits, 4 sulfur  
**62 gr M855 FMJ-SS, black powder**: 24 gr black powder = 5 black powder, 19 small rifle primers, 4 lead bits, 3 copper or brass bits

**7.62x39mm** (20 7.62x39 cases per batch)  
**124 gr FMJ brass-cased**: 24.5 gr Hodgdon H4198 = 5 blasting powder, 19 large rifle primers, 13 lead bits, 4 copper or brass bits  
**123 gr JHP/SP brass-cased**: 24.5 gr Hodgdon H4198 = 5 blasting powder, 19 large rifle primers, 13 lead bits, 3 copper or brass bits  
**124 gr FMJ brass-cased, black powder**: 24.5 gr black powder = 5 black powder, 19 large rifle primers, 13 lead bits, 4 copper or brass bits

**7.62x51mm** (20 7.62x51 cases per batch)  
**147 gr M80 FMJ**: 44.5 gr Hodgdon Varget = 8 blasting powder, 19 large rifle primers, 14 lead bits, 6 copper or brass bits  
**175 gr M118LR OTM**: 41.5 gr Hodgdon Varget = 8 blasting powder, 19 large rifle primers, 18 lead bits, 5 copper or brass bits  
**168 gr BTHP**: 44 gr Hodgdon Varget = 8 blasting powder, 19 large rifle primers, 18 lead bits, 5 copper or brass bits  
**128 gr M993 AP**: 45 gr factory ball powder = 9 blasting powder, 19 large rifle primers, 1 lead bits, 4 copper or brass bits, 12 steel bits  
**147 gr incendiary (stand-in)**: 44.5 gr Hodgdon Varget = 8 blasting powder, 19 large rifle primers, 11 lead bits, 6 copper or brass bits, 4 sulfur  
**147 gr M80 FMJ, black powder**: 44.5 gr black powder = 8 black powder, 19 large rifle primers, 14 lead bits, 6 copper or brass bits

**12 gauge** (10 12 gauge hulls per batch)  
**00 buckshot, 9 x .33 in**: 36 gr Alliant Blue Dot = 3 blasting powder, 9 shotshell primers, 30 lead bits, 9 flax fibers  
**#4 buckshot, 27 x .24 in**: 29.5 gr Alliant Unique = 3 blasting powder, 9 shotshell primers, 33 lead bits, 9 flax fibers  
**1 oz Foster slug**: 36 gr Alliant Herco = 3 blasting powder, 9 shotshell primers, 27 lead bits, 9 flax fibers  
**Dragon's breath (stand-in)**: 20 gr Hodgdon Universal = 2 blasting powder, 9 shotshell primers, 15 lead bits, 2 sulfur, 9 flax fibers  
**#7.5 birdshot, 1 1/8 oz (394 pellets)**: 19 gr Alliant Unique = 2 blasting powder, 9 shotshell primers, 30 lead bits, 9 flax fibers  
**00 buckshot, 9 x .33 in, black powder**: 36 gr black powder = 3 black powder, 9 shotshell primers, 30 lead bits, 9 flax fibers

**.50 BMG** (10 .50 BMG cases per batch)  
**661 gr M33 ball**: 236 gr Hodgdon H50BMG = 21 blasting powder, 9 .50 BMG primers, 6 lead bits, 14 copper or brass bits  
**707 gr M2 AP**: 236 gr Hodgdon H50BMG = 21 blasting powder, 9 .50 BMG primers, 2 lead bits, 12 copper or brass bits, 30 steel bits  
**619 gr M20 APIT**: 236 gr Hodgdon H50BMG = 21 blasting powder, 9 .50 BMG primers, 5 lead bits, 11 copper or brass bits, 2 sulfur  
**661 gr M33 ball, black powder**: 236 gr black powder = 21 black powder, 9 .50 BMG primers, 6 lead bits, 14 copper or brass bits

**.30-30** (20 .30-30 cases per batch)  
**150 gr RN InterLock (soft point)**: 31 gr Hodgdon Varget = 6 blasting powder, 19 large rifle primers, 15 lead bits, 5 copper or brass bits  
**160 gr FTX LEVERevolution**: 30 gr Hodgdon Varget = 6 blasting powder, 19 large rifle primers, 16 lead bits, 5 copper or brass bits  
**150 gr RN InterLock (soft point), black powder**: 31 gr black powder = 6 black powder, 19 large rifle primers, 15 lead bits, 5 copper or brass bits

**.30-06** (20 .30-06 cases per batch)  
**150 gr M2 ball**: 45 gr Hodgdon H4895 = 9 blasting powder, 19 large rifle primers, 14 lead bits, 6 copper or brass bits  
**165.7 gr M2 AP**: 47 gr factory ball powder = 9 blasting powder, 19 large rifle primers, 3 lead bits, 7 copper or brass bits, 13 steel bits  
**180 gr Power-Shok soft point**: 55 gr IMR / Hodgdon 4350 = 10 blasting powder, 19 large rifle primers, 19 lead bits, 4 copper or brass bits  
**150 gr M2 ball, black powder**: 45 gr black powder = 9 black powder, 19 large rifle primers, 14 lead bits, 6 copper or brass bits

**.357 Magnum** (30 .357 Magnum cases per batch)  
**158 gr JSP**: 15.8 gr Hodgdon H110 / Winchester 296 = 5 blasting powder, 29 small pistol primers, 26 lead bits, 6 copper or brass bits  
**125 gr JHP**: 20.5 gr Hodgdon H110 / Winchester 296 = 6 blasting powder, 29 small pistol primers, 20 lead bits, 5 copper or brass bits  
**158 gr LRN .38 Special**: 3.8 gr Alliant Unique = 1 blasting powder, 29 small pistol primers, 31 lead bits  
**158 gr JSP, black powder**: 15.8 gr black powder = 5 black powder, 29 small pistol primers, 26 lead bits, 6 copper or brass bits

**.303 British** (20 .303 British cases per batch)  
**174 gr Mk VII ball**: 38.5 gr IMR 4895 = 7 blasting powder, 19 large rifle primers, 17 lead bits, 6 copper or brass bits  
**174 gr W Mk I armour-piercing**: 37 gr factory Cordite MDT 5-2 = 7 blasting powder, 19 large rifle primers, 6 lead bits, 5 copper or brass bits, 12 steel bits  
**180 gr Power-Shok soft point**: 39 gr IMR 4895 = 7 blasting powder, 19 large rifle primers, 19 lead bits, 4 copper or brass bits  
**174 gr Mk VII ball, black powder**: 38.5 gr black powder = 7 black powder, 19 large rifle primers, 17 lead bits, 6 copper or brass bits

**7.62x25mm Tokarev** (30 7.62x25 Tokarev cases per batch)  
**85 gr Type P ball**: 7.4 gr Accurate No. 7 = 2 blasting powder, 28 small pistol primers, 12 lead bits, 5 copper or brass bits  
**85 gr Pst steel core**: 8 gr factory P-125 = 2 blasting powder, 28 small pistol primers, 5 lead bits, 5 copper or brass bits, 8 steel bits  
**85 gr Type P ball, black powder**: 7.4 gr black powder = 2 black powder, 28 small pistol primers, 12 lead bits, 5 copper or brass bits

**7.62x54mmR** (20 7.62x54mmR cases per batch)  
**148 gr L light ball**: 50.5 gr Hodgdon H380 = 10 blasting powder, 19 large rifle primers, 14 lead bits, 5 copper or brass bits  
**145 gr 7N13 steel-core AP**: 50 gr factory (Berdan primed) = 9 blasting powder, 19 large rifle primers, 6 lead bits, 5 copper or brass bits, 9 steel bits  
**160 gr B-32 API**: 50 gr factory (Berdan primed) = 9 blasting powder, 19 large rifle primers, 4 lead bits, 6 copper or brass bits, 4 sulfur  
**152 gr 7N1 sniper**: 43.9 gr IMR 3031 = 8 blasting powder, 19 large rifle primers, 10 lead bits, 6 copper or brass bits  
**180 gr S&B soft point**: 45.5 gr Hodgdon Varget = 9 blasting powder, 19 large rifle primers, 19 lead bits, 4 copper or brass bits  
**148 gr L light ball, black powder**: 50.5 gr black powder = 10 black powder, 19 large rifle primers, 14 lead bits, 5 copper or brass bits

**7.92x57mm Mauser** (20 7.92x57mm Mauser cases per batch)  
**198 gr s.S. ball**: 46 gr IMR 4064 = 9 blasting powder, 19 large rifle primers, 19 lead bits, 7 copper or brass bits  
**183 gr S.m.K. armour-piercing**: 46 gr factory nitrocellulose = 9 blasting powder, 19 large rifle primers, 7 lead bits, 6 copper or brass bits, 12 steel bits  
**170 gr Power-Shok soft point**: 45 gr IMR 4064 = 9 blasting powder, 19 large rifle primers, 18 lead bits, 4 copper or brass bits  
**198 gr s.S. ball, black powder**: 46 gr black powder = 9 black powder, 19 large rifle primers, 19 lead bits, 7 copper or brass bits

## Corroded rounds

9mm Parabellum: 1 round gives 1 lead bit and a worn case.  
.45 ACP: 1 round gives 2 lead bits and a worn case.  
.22 LR: 4 rounds give 1 lead bit and 4 spent .22 cases.  
12 gauge: 1 round gives 3 lead bits and a worn hull.  
.357 Magnum: 1 round gives 1 lead bit and a worn case.  
.30-30 Winchester: 1 round gives 1 lead bit and a worn case.  
.30-06 Springfield: 1 round gives 1 lead bit and a worn case.  
5.56x45mm NATO: 1 round gives 1 lead bit and a worn case.  
7.62x39mm: 1 round gives 1 lead bit and an iron scrap bit.  
7.62x51mm NATO: 1 round gives 1 lead bit and a worn case.  
.50 AE: 1 round gives 2 lead bits and a worn case.  
.50 BMG: 1 round gives 4 lead bits and a worn case.  
.303 British: 1 round gives 1 lead bit and a worn case.  
7.62x25mm Tokarev: 1 round gives 1 lead bit and a worn case.  
7.62x54mmR: 1 round gives 1 lead bit and a worn case.  
7.92x57mm Mauser: 1 round gives 1 lead bit and a worn case.

The .22 LR is rimfire: its small bullet needs four rounds for one bit of lead, and the four spent cases cannot be reloaded but melt down to brass, like the ones your rifle leaves. The 7.62x39mm has a steel case that does not survive, so you get an iron scrap bit instead. The 12 gauge returns a worn hull. Worn cases and hulls can be reloaded like any others with a press, a primer, powder and lead: see Handloading.

## Hunting

**Which gun for which game**  
Hunting in Vintage Story is a matter of matching the load to the animal. The numbers below are hits to kill at 50 m with the standard load of each gun: every bullet landing in the body, vanilla armor ignored, server defaults (the full tables are on Shots to kill).

**Small game: hares, chickens and fowl**  
A hare has 3 HP and a bullet or a handful of pellets is plenty. The Marlin 39A with .22 LR does 3.1 damage at 50 m: one body hit kills a hare out to about 50 m, and it takes 7 hits for a deer, so leave big game alone. Take .22 subsonic with a suppressor for a rifle you can barely hear, and keep them for what matters: a rimfire case cannot be reloaded, so new rounds wait for the iron-age .22 LR rimfire die (60 per batch from brass bits, priming compound, powder and lead). The Winchester Model 21 with 12 gauge birdshot is the bird gun: at 20 m a full pattern of #7.5 kills a hare and takes only about a fifth of a deer's health, and the effective range ends around 25 m (the pellets are far too light to reach the vitals of anything big). The Marlin is the better rifle at range, the shotgun the better gun for a flushing bird.

**Deer and elk**  
A deer has 21 HP and an elk 30. The Marlin 336 fires the .30-30 Winchester: 3 hits for a deer at 50 m, 4 for an elk, and the polymer-tip load is a little better (2 for a deer) and flatter at range. It is the handy brush gun: quick to the shoulder, a good 100 m. For longer shots take the Winchester Model 70 with the .30-06 soft point: 2 hits for a deer and 2 for an elk at 50 m, still dependable past 150 m, and the optic slot takes the scope. Aim for the head and the multiplier does the rest.

**Bears and things that bite back**  
A bear has 64 HP. Do not meet it with a .22 (21 hits) or a .30-30 (9). The Winchester Model 70 needs 4 body hits with soft points or ball; the M1 Garand needs 7 but fires 8 in a row; the S&W .357 Magnum (10 hits) is the sidearm for when it gets close. A shotgun with buckshot at point blank is the other answer. Birdshot is not.

**The cartridges, briefly**  
.22 Long Rifle: 1887, from the J. Stevens Arms and Tool Company, and the most produced cartridge in the world. It is a rimfire: the primer is in the rim of a thin case, so the fired case cannot be reloaded. The game still gives the spent case back: melt it down to brass in a crucible.

.30-30 Winchester: 1895, introduced with the Winchester Model 1894, the first American sporting cartridge made for smokeless powder. A round nose is what a tube magazine needs (a pointed bullet could set off the primer ahead of it), which is why the polymer tip, a 2000s invention, is soft and flexible. The Marlin 336 followed in 1948 and became one of the most popular deer rifles in America.

.30-06 Springfield: adopted by the U.S. Army in 1906 and carried through two world wars in the Springfield, the Garand and the BAR. After the war it became the great American big-game cartridge, and the Winchester Model 70 (1936) was built around it. The M2 ball and the black-tipped armor-piercing round are the military loads; the soft point is the hunter's.

.303 British: adopted by the British Army in 1888 and the round of the Lee-Enfield SMLE and the Lewis gun through both world wars; the 174 grain Mk VII spitzer ball came in 1910. A rimmed case like the .30-30, nearly as strong as the .30-06. The soft point took deer and moose across the Commonwealth.

7.62x25mm Tokarev: the Soviet pistol and submachine gun round of 1930, a hotter copy of the 7.63 Mauser in a small bottleneck case: the 85 grain Type P ball leaves the PPSh-41 at about 1600 fps, and the shorter TT-33 at about 1400. A fast, light bullet that goes through a lot and stops little; it is not a hunting round.

7.62x54mmR: adopted by the Russian army in 1891 with the Mosin-Nagant three-line rifle and still in service, the oldest military cartridge in use. A rimmed case like the .303 British and about as strong as the .30-06; the 148 grain light ball came in 1908. The Mosin-Nagant M91/30 and the SVD Dragunov fire it, and the soft point is a common hunting load for deer, elk and boar.

7.92x57mm Mauser: the German service round from 1888; the pointed S bullet (adopted in 1903, in service by 1905) brought the wider 8.2 mm bullet it still has today, and the heavy 198 grain s.S. boat-tail ball became the standard load in the 1930s, the round of the Mauser Kar98k, the MG 34 and the MG 42 through the Second World War. A rimless case, a little stronger than the .30-06 in its military loading. As the 8x57 IS it is still one of the most common hunting cartridges in Europe, and the soft point is the hunter's load.

.357 Magnum: 1935, when Smith and Wesson lengthened the .38 Special case at the urging of Elmer Keith and Phil Sharpe so that the hot load could not fit an old revolver. The new gun was the first magnum handgun, the later Model 27, and it still fires .38 Special (cheap and mild, with its own, shorter cases) from the same cylinder.

12 gauge birdshot: a 2 3/4 inch shell with about 390 pellets of #7.5 shot (2.4 mm). The game simulates 24 representative pellets that fly like the real ones and carry their share of the energy, but a wound factor stops pellets from reaching the vitals of big animals.

**Setting up**  
The Winchester Model 70 and the Marlins take a scope or red dot; the Marlin 39A and the Model 70 also take a suppressor. Hunting rifles and the Garand hang on the sling at your back (Slings and holsters), the revolver in a holster. Spent .30-30, .30-06, .303, 7.62x54R, 7.92x57, .357 and .38 cases can be reloaded: see Handloading.

There are also the Thompson M1928A1 (.45 ACP, 1928), the Browning Automatic Rifle (.30-06, 1918) and the Lewis gun (.303 British, 1915, a 47 round pan on top), and the MP40 (9 mm, 1940, a 32 round stick magazine, automatic only). They are war guns, not hunting guns: expect to spend a lot of lead for one deer. The Lee-Enfield SMLE (.303 British, 1916) is a war rifle too, but with soft points it hunts deer and elk much like the Model 70; it has iron sights only, and its ten rounds go in from the top, five at a time on a charger. The Mauser Kar98k (7.92x57mm Mauser, 1935) is its German counterpart and hunts the same way with soft points: iron sights, five rounds from a stripper clip. The PPSh-41 (7.62x25 Tokarev, 1941) empties a 71 round drum at about 1000 rounds a minute: a gun for close fights, not for game. The MG 42 (7.92x57mm Mauser, 1942) is louder and faster still: 1200 rounds a minute from a 50 round belt, best fired in short bursts from its bipod. The sawn-off Winchester 21 is the bird gun cut down at the bench: two shells and a very wide pattern for across a room, and it fits the holster.

The Mosin-Nagant M91/30 (7.62x54mmR, 1930) is a war rifle that hunts like the SMLE: iron sights, five rounds pressed in from a stripper clip, and a spike bayonet. The SVD Dragunov (7.62x54mmR, 1963) is a semi-automatic marksman rifle with a fixed PSO-1 scope and a ten round magazine: each shot hits softer than the Mosin, but it fires as fast as you can aim.

## Gun era limit

**The years**  
Lewis gun 1915, SMLE 1916, BAR 1918, M1911A1 1924, Thompson 1928, Winchester Model 21 1931, S&W .357 Magnum 1935, M1 Garand and Winchester Model 70 1936, Marlin 39A 1938, Marlin 336 1948, AK-47 1949, Remington 870 1950, M79 and RPG-7 1961, MP5 1966, SPAS-12 1979, Barrett M82 1982, Desert Eagle 1983, M249 1984, M9 1985, M4A1 1994, UMP45 1999, M40A3 2001, SCAR-H 2007. Attachments follow their own years (scope 1908, suppressor 1909, Thompson drum 1921, AK bayonet 1953, M203 1969, red dot 1975, laser and foregrip 1985, M9 bayonet 1986, ACOG 1995) and never come before the guns they fit; grenades: M67 1968, M84 1990.

**Starting kit**  
The starting kit never hands out a gun past the limit: if the starter weapon is too new, it gives the first allowed of the Lee-Enfield SMLE, M1911A1, BAR and Lewis gun instead, with loose rounds worth the same damage. Up to 1918 every starter weapon becomes a Lee-Enfield SMLE with 10 + 24 .303 rounds; up to 1945 the Marlin 336 and the Remington 870 do. See World settings.

**Servers**  
The setting is read when the server starts, so a change applies after a restart. The server option EraLimit overrides it: a year, 0 to follow the world setting, -1 for no limit. See Server settings.

## Server settings

**The options most servers touch**  
GlobalDamageMult and PlayerDamageMult scale damage; HeadshotMult and EnableHeadshots the headshot bonus; PreciseHits (bullets must strike the creature model, headshots on its head) and HitForgiveness (how near a miss still hits, 0.08 blocks); EnableJamming and EnableDurability the wear system; NoiseAttractsMobs and NoiseRadiusMult how gunshots alert creatures; RecoilMult, SpreadMult and ReloadTimeMult handling; ExplosionBlockDamage (off, material or all), ExplosionProtectContainers, ExplosionBlockDropChance, ExplosionMaxBlocks and BulletsBreakGlass block damage; EnableAmmoTypes the special rounds; CasingRecovery (inventory, ground or off) and CasingRecoveryChance the spent cases for handloading; DisabledGuns removes guns by id (for example barrett or rpg7); RustedGunLoot and RustedGunLootMult the ruin loot (RuinAmmoLootMult only its rounds, cases and primers); GunOverrides per-gun stats; TestMenuMode who may open the test menu (Off, Creative or Always: the pre-release default lets every player with the gamemode privilege use it); and the Gore block for the damage visuals.

BallisticsMode: **realistic** (default) simulates every bullet with its real muzzle velocity, drop, drag and time of flight, energy-based damage, penetration through soft blocks and ricochets off stone and metal; **hitscan** restores the old instant shots. BallisticWind (default on) lets the world wind drift bullets at long range.

**New in 0.500.0-pre.2**  
**Wildlife:** NoiseScaresAnimals (prey flees from gunfire) and NearMissStartles (a bullet passing close startles a creature, even from a suppressed gun). **Aim:** CrouchSpreadMult (0.7: spread while crouched). **Bosses:** BossDamageMult (0.17: all Modern Arsenal damage to bosses is cut to about a sixth (a third of the earlier 0.5 default), so a boss takes a real fight and no storm boss dies to one sniper headshot; see Shots to kill).  
**Hearing:** EnclosedNoiseMult (1.4: gunshots in caves and rooms alert creatures further), DistantGunshots, DistantRangeMult (2.5) and SpeedOfSoundDelay (see Hearing and sound).  
**Grenade launchers:** the Launchers block: Enabled, DamageMult, BlockDamageRadiusMult, ArmingMinM and ArmingMaxM (fuze arming distance, 14 to 27 m); DisabledGuns also accepts m79 and m203 (see Grenade launchers).  
**Tripod:** the Tripod block: Enabled, SpreadMult (0.35) and RecoilMult (0.3) on the mount, TraverseDeg (25.3), ElevationDeg (17.4) and DepressionDeg (11.25), the real M192 limits (see Tripod-mounted machine gun).  
**Bayonets:** EnableBayonet, BayonetDamageMult, BayonetCooldownMult and BayonetWearMult (see Bayonets).  
**Slings and holsters:** EnableHolster (the draw / stow key) and HolsterDrawTimeMult (time until a drawn gun can fire; see Slings and holsters).  
**Machine guns (0.520):** EnableBipods, BipodRecoilMult (0.4), BipodSwayMult (0.3) and BipodSpreadMult (0.7) (see Machine guns).

A gun in DisabledGuns cannot be fired, and it is also taken out of trader stock and of the rusted-gun loot at run time. The world setting Gun era (Create World screen) caps the guns by year (see Gun era limit); the server option EraLimit overrides it (a year, 0 = follow the world setting, -1 = no limit) and applies after a restart. The world setting Starter weapon picks the gun of the starting kit; StartingKit false turns the kit off and a StartingKitItems list replaces it (null, the default, follows the world setting; see World settings).
