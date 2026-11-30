Positive Rate @VERSION@: source code of its parts under the GNU GPL and LGPL

The downloads of Positive Rate contain one part under the GNU General Public
License, and the Linux AppImage one more under the GNU Lesser General Public
License. This archive is their source code, as those licenses ask. Positive
Rate's own source code is not in it. Positive Rate is published at @SITE_URL@

c172p-model/
    The Cessna 172P model of the 3D replay (web/models/c172p/c172p.glb),
    GNU GPL version 2 or later.
    upstream/   the files it is made from, unchanged, from
                https://github.com/c172p-team/c172p at commit
                @C172P_COMMIT@
                with that project's LICENSE and README.md (its authors).
    converter/  the program that makes the model from them (MIT license, part
                of Positive Rate). Needs Node.js and ImageMagick:
                node converter/c172p-to-glb.mjs upstream c172p.glb

appimage-runtime/
    The runtime that starts the Linux AppImage (see RUNTIME-NOTICES.txt in
    the AppImage), and the library it contains under the GNU LGPL 2.1.
    type2-runtime-20251108.tar.gz   its source, MIT license, from
                https://github.com/AppImage/type2-runtime (tag 20251108);
                patches/libfuse is the one change it makes to libfuse, and
                scripts/ builds it.
    fuse-3.15.0.tar.xz   libfuse 3.15.0, GNU LGPL version 2.1, from
                https://github.com/libfuse/libfuse/releases
