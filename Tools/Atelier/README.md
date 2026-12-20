# Mulberry character assets

Unity loads the 15 baked appearances from `Assets/_Project/Resources/Atelier`. The two Python scripts are optional authoring tools. A normal project checkout uses the baked files directly.

- The mesh, targets and skin weights are from [MPFB](https://github.com/makehumancommunity/mpfb2/tree/master/src/mpfb/data). See the [CC0 data license](https://github.com/makehumancommunity/mpfb2/blob/master/LICENSE.md). The Python scripts here implement the data import independently.
- Clothing, shoes, skin, eyes, brows and short hair use the [MakeHuman system assets](https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html).
- Additional hair by Toigo, Rehmanpolanski and Culturalibre comes from [Hair 01](https://static.makehumancommunity.org/assets/assetpacks/hair01.html). Only the CC0 archives are used. See [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).
- The existing PuppetMaster animation target and animations remain subject to the project's separate RootMotion license.

To rebuild, use Python 3.10 or later. Run `python Tools/Atelier/fetch.py` and then `python Tools/Atelier/bake.py` from the project directory. The cache in Library is disposable. Source file checksums are recorded in sources.sha256. Edit the profiles at the end of bake.py to change the fitted geometry. The authoring tool exports only the skin on the head, neck, hands and visible lower legs.

Each .bytes file starts with 18 little-endian float3 joint centres, then a sequence of layers. Each layer stores kind and name length as bytes, vertex and index counts as int32, a UTF-8 texture name, and a vertex stream of position, UV and four bone indices and weights. Triangles are uint32. Atelier.cs binds them to the rig. The fit assumes the stock Pilot Root bone hierarchy.

To refresh portraits, run Rossi.Editor.RosterStudio.Shoot() in an isolated LittleItaly Play Mode session. Keep the Game View open. It writes to Builds/Portraits. Copy the resulting JPEGs into Assets/_Project/Resources/Portraits, retaining existing Unity metadata. Player cards and the I-key dossier load the corresponding look number.
