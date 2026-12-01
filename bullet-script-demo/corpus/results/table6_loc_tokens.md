| Pattern | LOC BulletScript | LOC JSON | LOC C# | Tokens BulletScript | Tokens JSON | Tokens C# |
| --- | --- | --- | --- | --- | --- | --- |
| P01_ring (control) | 5 | 36 | 12 | 67 | 843 | 109 |
| P02_fan (control) | 5 | 19 | 13 | 75 | 336 | 119 |
| P03_speed_rings | 12 | 108 | 12 | 111 | 3797 | 135 |
| P04_spiral | 7 | 60 | 11 | 87 | 1664 | 104 |
| P05_pulses | 12 | 92 | 12 | 110 | 2740 | 134 |
| P06_growing | 7 | 102 | 15 | 90 | 2920 | 133 |
| P07_flower | 17 | 84 | 15 | 157 | 2727 | 177 |
| P08_windmill | 22 | 588 | 18 | 211 | 18452 | 220 |
| P09_two_phase | 13 | 60 | 16 | 132 | 1612 | 160 |
| P10_boss | 22 | 107 | 28 | 290 | 3131 | 342 |
| **Total, all 10** | 122 | 1256 | 152 | 1330 | 38222 | 1633 |
| **Total, loops/derived (P03-P10)** | 112 | 1201 | 127 | 1188 | 37043 | 1405 |
| **Total, controls (P01-P02)** | 10 | 55 | 25 | 142 | 1179 | 228 |

BulletScript vs JSON, loops/derived: 91% fewer lines, 97% fewer tokens.
BulletScript vs C#, loops/derived: 12% fewer lines, 15% fewer tokens.
