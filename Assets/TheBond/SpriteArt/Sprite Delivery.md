# The Bond — sprite-only delivery

File names end in the actual PNG dimensions. Import the .unitypackage through Assets > Import Package > Custom Package, or copy the Assets folder from the ZIP into the project with its .meta files.

- 64×64: 128 character frames, 16 gate frames, and 8 terrain/metal sprites.
- 32×32: 8 small props and 4 detail sprites.
- Backgrounds are separate: 480×270 full views and parallax layers, plus 97×12 cloud strips. These are scene art, outside the gameplay sprite grid.

Character and prop pixels are preserved at their original size on transparent canvases. Character pivot is (32, 16) in pixels measured from the bottom-left. Gate pivot is (32, 2). The 64×64 platforms preserve the original 8 px borders and repeat their center pixels. Sprite manifest lists frame order, animation timing, dimensions and pivots.

Unity imports PNGs as single Point-filtered sprites with no mipmaps or compression. The import metadata uses 32 pixels per unit consistently. Pixel dimensions and PPU are independent settings. This delivery contains PNGs, Unity sprite metadata, and the art manifest.
