# Cessna 172P model

`c172p.glb` is the aircraft shown in the 3D replay. It is made from the Cessna 172P of the
[FlightGear c172p team](https://github.com/c172p-team/c172p): the outside of the aircraft from
`Models/c172-common.ac`, with the N301DP paint scheme, textures reduced to 1024 pixels.

**License:** GNU General Public License, version 2 or later (`LICENSE.txt`), like the aircraft it comes from.
This covers the model only. The rest of Positive Rate is under the MIT license, and works without this folder:
when the model is missing, the replay shows a plain stand-in.

**Source and how it was made:** `dev/model/c172p-to-glb.mjs` in this repository builds the file from a checkout
of the c172p repository, at commit `06c5f733d603e6d53c8d7f4c1300ffbbfd39f86a` (made, last rebuilt
unchanged in November 2026). Every release of Positive Rate is published with an archive, `positiverate-<version>-gpl-sources.tar.gz`,
that holds the files it is made from and the converter. The changes from the original are: the cabin, click areas, tie-downs, and covers are
left out, the windows are dark, the parts that move are placed on their hinges, and the format is binary glTF.
