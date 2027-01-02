# Custom Items for Doujin Shop Simulator

Every folder in `Items` becomes a product you can order, shelve and sell, a decoration, a floor or a wallpaper for your shop, a series of capsule toys,
or a set for the game's YOIBANA card game with its own booster packs and boxes.

The mod adds an app to the shop PC, **Item Maker**, where you make items while you play. You buy them in **Order stock**, under the **Custom** tab.

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (the `win_x64` version 5.4) into the game folder, next to `DoujinShopSimulator.exe`, and start the game once.
2. Choose a download from the [latest release](https://github.com/Rantark/doujin-shop-custom-items/releases/latest) and unzip it into the same folder:
   - `CustomItems-….zip`: everything, the mod and the Windows program `Custom Item Maker.exe`. The program then lies next to `DoujinShopSimulator.exe`.
   - `CustomItems-ModOnly-….zip`: only the mod. You make items in the game, nothing else is needed.
   - `Desktop-Item-Maker-….zip`: only the Windows program, to add it later. It needs the mod.
3. Start the game.

If your antivirus blocks the download with the Windows program, take the one with only the mod. The program is not signed, and some antivirus programs distrust that.

## Make an item in the game

Open **Item Maker** on the shop PC. Choose a type, add a picture or 3D model and a title, and press Save. The item is in the store at once, under **Custom**, without a restart.
For a **keychain**, all it needs is a PNG with a transparent background: it cuts the 3D charm out of it.
For **capsule toys** and **card sets**, add all the pictures in one go. The machine card, the card frames, the pack and the box are drawn for you.

- It opens and changes the items you already have, too. You can switch them off and on, duplicate and delete them.
- Changes show on what you buy from then on. Copies already in your shop may keep their old look until you load the save again.
- **Available from day** makes an item wait: until that day of your save, the store shows it as locked with the day it comes, and customers do not ask for it. Left empty, it is sold from the first day. It works for every type of item.
- On the shelf, an item's price tag starts at its list price and follows when you change the list price. A price you set yourself with the price gun stays until then. The labels on storage racks show the new name and picture as soon as you save.
- If you leave the app without saving, your changes wait there until you quit the game.
- Ctrl+S saves, Ctrl+N starts a new item in the pack of the item on screen.

`Custom Item Maker.exe` in the game folder is the same editor as a Windows program, if you took a download that has it. Use whichever you like, both work on the same `Items` folder.
There you can also drop files onto the window. What you save there while the game runs is loaded when you next press the **Custom** tab.

A few rare things are only possible by hand, and the editors leave them as they are:
`pages_en`, `skin.png` and `print_run`, and the exact odds and card values of a series.

## Text, layout and cropping

Press **Text and layout** under the pictures to put words on a cover, spine or back, or on a capsule toy or card.

- **Ready-made** gives you a finished look in one click: Action manga, Romance, Comedy, Dark tale, Magazine, Retro game or Simple. It uses the title, number and circle you filled in and also makes the spine and the back. You can change every part afterwards.
- **Stickers from this item** puts the item's own pictures on the one you are making: prizes or cards on the machine or pack picture, or the cover on a back. They are cut out with a white edge, which you can switch off. **All in a row** places up to 8 prizes at once, without the secret ones. A sticker is a copy, so put it on again after changing a prize's picture.
- Add text, pictures, boxes, circles, bursts, speech bubbles and a barcode. Drag them to move them. The corners change the size, the round handle turns them.
- Text can have an outline, run down the spine, or stand in Japanese columns.
- Your text stays editable when you open the item again. If you replace the finished picture file by hand, the mod uses your file and forgets the text.
- **Crop** under a picture lets you choose which part shows: drag the frame, and scroll to make it smaller or larger. The whole picture is kept, so you can choose again later.
- **Enlarge** shows a picture large. Scroll to zoom in and drag to look around. The magnifier on a generated picture does the same.

There are 11 fonts. Dela Gothic One, Rounded M+ and Yusei Magic look like the game's own lettering, the others suit action, romance, comedy, horror and retro covers.
**Add a font** adds your own (TTF, OTF or TTC). It is copied to `Fonts` in the mod's folder.

## Manga pages

For manga, doujinshi and magazines there are two buttons above the pages:

- **New manga page** starts a page with panels. Choose how the page is divided, then **Choose pictures** or **Make pictures**: they go into the panels in reading order, from right to left. Click a panel to change its picture, move or zoom what shows of it, or cut the panel in two, straight or slanted.
- **Picture across two pages** makes one large picture that covers both pages of the open book. It can have panels too. Keep faces and words away from the dashed line, that is the fold.

On both you can add **speech bubbles, thought bubbles, shouts, whispers and caption boxes**, **sound effects** in English or Japanese, and **focus and speed lines**. Click a bubble to write in it; the red dot moves the end of its tail. Everything can be changed later with the pencil under the page, and pages you already have can get bubbles and sounds the same way.

**Your own layouts and sound effects.** Add, move, size and cut panels until the page is divided the way you like, then press **Save this layout**. For a sound, press **Make your own**, or write any text, choose its font, colours and slant, and press **Save as a sound effect**. Both are then in the list for every page. They are small files in `Manga/Layouts` and `Manga/Sounds` in the mod's folder. To share one, send that file; the other person puts it into the same folder.

The first page of a book stands beside the title page. After that, pages 2 and 3 face each other, then 4 and 5, and so on. When a picture across two pages lands in the wrong place, the maker says so, and one click adds an empty page before it.

**Full pages, without margins and page numbers** is for magazines and art books. The game prints every page with a white margin and a number. With this box ticked, each picture covers its whole page. Pictures with another shape than the page lose a little at the edges: 1000 x 1422 fits manga exactly, 1000 x 1412 doujinshi and magazines. **Read the book** shows you how it will look.

## Let ComfyUI draw the pictures

Both editors have a **Make a picture** button. You describe the picture, [ComfyUI](https://www.comfy.org/download) on your own computer draws a few, and you pick one.
It works for every picture: covers, spines, backs, pages, decorations, capsule toys and cards. It can also fill a background or add a picture in **Text and layout**. This is optional, everything else works without it.

### Set up ComfyUI

You need a computer that can run it. A graphics card with 6 GB of memory or more is best. Skip step 1 if you already have ComfyUI.

1. **Install it.** Get ComfyUI from [comfy.org/download](https://www.comfy.org/download) and follow its installer. If you prefer the portable version for Windows, get it from [ComfyUI's GitHub page](https://github.com/comfyanonymous/ComfyUI), unzip it, and start it with `run_nvidia_gpu.bat`.
2. **Start it** and wait until its own window or web page opens. Leave it running while you make pictures.
3. **Open the editor**, choose a type, and press **Make a picture**. It finds ComfyUI by itself at `http://127.0.0.1:8188` (the usual address) and `http://127.0.0.1:8000` (the desktop app).
4. **Choose a model.** If you have none, press **Download Anima** in the editor. It fetches Anima Turbo, a small anime model, and its two helper files (5.6 GB) and puts them in the right folders.
5. **For transparent backgrounds**, press **Download BiRefNet** (0.44 GB) when the editor offers it. Keychains, cutouts, floor stickers and capsule toys use it.
6. **Describe the picture**, for example `1girl, witch, red cloak, holding a lantern, night forest, smile`, and press the button.

### Choose a pose

Under **Pose** you decide how the figure stands or sits. It works with Anima and with SDXL models such as Illustrious, NoobAI and Pony.

1. The first time, press **Download it** if the editor offers it: 8 MB for Anima, 2.5 GB for SDXL models. Anima needs an up-to-date ComfyUI for this.
2. Press **Find poses online**. A [gallery of poses](https://ai-pose-depth-gallery.pages.dev/) by ギア (@giaaibusi) opens in your browser. It is in Japanese and **also has 18+ poses**. Open a pose and press the download button below it.
3. Press **Use my own pose** and choose that file. In the Windows program you can also drop it onto the window.
4. **Name the pose in your description too**, for example `sitting` or `waving`. That helps a lot, above all with Anima.

- If the picture does not follow the pose, choose **Closely**. If faces or colours suffer, choose **Loosely**.
- On tall, narrow pictures such as a dakimakura or a spine, a pose with wide arms or legs loses something at the sides. Standing poses fit best there.
- A pose has to be a depth picture: grey, with a light figure in front of something dark. [PoseMy.Art](https://posemy.art/) can make them too.
- The poses you add stay in `Poses` in the mod's folder, only on your computer. They are never part of an item or an export.
- The gallery's author allows using the poses one at a time for your pictures, but not passing them on or downloading them in bulk. That is why none come with this mod.

### Paint your text

Titles and sound effects can be made of fire, ice, candy, gold, neon and more. In **Text and layout** or on a manga page, add a text, choose its font, and press **Paint this text**. Pick one of the looks or describe your own, for example `autumn leaves, orange and red`, make a few and use the one you like.

- The letters keep the shape of the font, so the words are always spelled right, in Japanese too. Thick fonts and a few words work best.
- The background is transparent, and the painted text can be moved, sized and turned like a picture.
- **Paint it again** makes another one. **Back to plain text** brings back the words, so you can change them.
- It uses the same extra file as the poses: 8 MB for Anima, 2.5 GB for SDXL models. The editor offers the download when it is missing. Your own workflows cannot paint text.

### Keep characters and scenes the same

For a manga, somebody should look the same on every page. Save them once under **Characters**, with a name, what they look like and a picture. Then click them for every picture they are in, and only describe what happens. You can choose up to three at a time.

- **What they look like does the work.** There is a box each for who they are, hair, eyes and face, body and clothes. Name everything that must never change. The picture is for you, to recognise them; the models in the list do not see it. A workflow of your own can follow it, see [Let your workflow follow a picture](#let-your-workflow-follow-a-picture). Small details can still differ from picture to picture, so make a few and pick the best.
- With two or three people in one picture, models sometimes mix up their looks. Drawing them in separate panels is safer.

A place is saved under **Scene** in the same way. Here the picture counts: new pictures start from it, so the room stays the same. **Closely** keeps the place exactly and makes people small in it, which suits a first panel. **Loosely** gives people more room. **Choose the part** picks the piece of the scene that shows, so that not every panel has the same view. A picture without people works best.

### Characters and series

**Characters and series**, at the bottom left in both editors, is the place to look after your characters and scenes without making an item. It works without ComfyUI too; only **Make a picture** needs it.

- **Characters** can have other outfits, for example a uniform or winter clothes. An outfit takes the place of the usual clothes, so keep clothes out of the other boxes. The picture maker then asks what they wear. There is also room for their personality and story, which is only for you.
- **Make a picture** draws a character or a scene from what you wrote. Pick the one you like, and it becomes their picture. For a character, choose **Portrait** or **Full body**; full body makes a taller picture.
- **Make a sheet** draws a character from the front, the side and the back in one wide picture and keeps it with them. Models do not always get all three views right, so make a few. You can also choose a sheet you already have.
- A **series** keeps together what belongs to one story: its characters, its scenes, its style, and what it is about. A character can be in several series, or in none.
- In the picture maker, choose the **Series**. It then shows only the characters and scenes of that series and chooses its style. Characters and scenes you make there join the series. It stays chosen until you change it.

A saved series also makes new items:

- **Next volume** opens a new item after the last volume. It counts the number in the title up and takes over the type, circle, rating, tags, prices and folder. Without a volume yet, the button says **First volume**.
- **Volumes and products** lists every item that has the name of the series in its **Series** box. Click one to open it. If you rename the series, its older items stay in the list.
- On a character, there are buttons for a poster, cutout, keychain, tapestry, dakimakura, clear file, mouse pad, boxed figure and floor sticker. Each opens a new item with the name filled in and the character already chosen for its picture. Nothing is kept until you save the item.

In the picture maker, **Copy the whole description** copies everything the model is told: your words, the characters, the scene and the style.

Characters from earlier versions are still there. Everything about how they look is in **Anything else**; move the clothes to **Usual clothes** before you add outfits.

All of this stays in `Characters`, `Scenes` and `Series` in the mod's folder, only on your computer. It is never part of an item or an export. It only leaves your computer when you share a series yourself:

### Share a series

Open the series under **Characters and series** and press **Save as a file** at the bottom. You get one zip file with the series, its characters with their outfits and sheets, its scenes, all their pictures, and its style. Send it to anyone who has the mod.

- To add one from somebody else, press **Open a series file**. You see everything in it first, and nothing is added until you press **Add series**.
- If you already use a name from the file for somebody else, choose **Use mine** or **Keep both**. Your own characters and scenes are never replaced. If you have a series with the same name, it gets the new ones.
- What it is about, and the personality and story of the characters, stay out unless you tick the box.
- ComfyUI writes its workflow into the pictures it makes. That is taken out of the pictures in the file.
- A LoRA is not included. The editor tells you its name, so that others can get it themselves.
- Items are not in the file. Share them with [Export](#share-items-and-add-items-from-others).
- Only share characters and pictures you are allowed to share.

### Use your own models

The list shows the Stable Diffusion 1.5, SDXL (also Illustrious, NoobAI and Pony) and Anima models that ComfyUI has. Put files into these folders inside ComfyUI's `models` folder, then open **Make a picture** again:

| File | Folder |
|---|---|
| Stable Diffusion 1.5 and SDXL models | `checkpoints` |
| LoRAs | `loras` |
| `anima-turbo-v1.2.safetensors` or another Anima model | `diffusion_models` |
| `qwen_3_06b_base.safetensors` (for Anima) | `text_encoders` |
| `qwen_image_vae.safetensors` (for Anima) | `vae` |
| `birefnet.safetensors` (removes backgrounds) | `background_removal` |
| `anima-lllite-depth-1.safetensors` (poses with Anima) | `model_patches` |
| `diffusers_xl_depth_full.safetensors`, or another depth ControlNet for SDXL (poses) | `controlnet` |

### Let your workflow follow a picture

Some models can draw a person from a picture. If you have such a workflow in ComfyUI, the editors can put the picture of your character into it:

1. In ComfyUI, double-click the title of the **Load Image** node that takes the person, and name it `Character`. Name it `Sheet` to get the character sheet instead.
2. Write `%prompt%` where the description goes, and save it with **Export (API)**.
3. Choose the file under "Your own workflow", then choose a character who has a picture.

- For two or three people, name the nodes `Character 1`, `Character 2` and `Character 3`, in the order you click them. If you choose fewer people, the last one is used again.
- Without a sheet, `Sheet` gets the picture, and the other way round.
- Such a workflow always needs a character with a picture. Keep another one for everything else.

### If it does not work

- **"ComfyUI is not running"**: start ComfyUI, wait until it has opened, and press "Try again".
- **It runs, but is not found**: look at the address of ComfyUI's web page, or in its settings, and type it in under "Address of ComfyUI", for example `http://127.0.0.1:8188`. Then press "Connect".
- **ComfyUI is on another computer**: start it there with `--listen`, and type in that computer's address, for example `http://192.168.1.20:8188`. Only do this in a network you trust. The editor cannot download models to another computer, so put them there yourself.
- **Your model is not in the list**: check its folder in the table above, and restart ComfyUI. Other kinds, such as Flux, only work with your own workflow, see below.
- **"This needs a newer ComfyUI"**: update ComfyUI. Removing backgrounds needs its RemoveBackground node.
- **It runs out of memory or is very slow**: the game and ComfyUI share the graphics card. Close the game and use `Custom Item Maker.exe`.

### Good to know about pictures

- For keychains, cutouts, floor stickers and capsule toys the background is made transparent. **Remove background** does the same with a picture you already have.
- Each picture is made for the item you are working on and finished in exactly its shape. The window tells you the size. A spine is so narrow that a wider picture is drawn, and you choose which part of it shows.
- You only see the pictures made for the kind of item and side you are filling. They are kept in `Generated` in the mod's folder.
- The bin on a picture, or **Delete all**, deletes them from your computer for good, after asking. Items that already use a picture keep their own copy. ComfyUI may keep a temporary copy until it is restarted.
- A **style** gives all your pictures the same look. Choose a ready-made one, or press "New style" and describe your own. It can include a LoRA from ComfyUI, made for the kind of model you use. The chosen style is used for every picture, in both editors, until you change it.
- "More settings" has the words that are always added or kept out, the steps and the guidance. Left empty, they suit the model.
- To use any other kind of model, build a workflow for it in ComfyUI, save it with **Export (API)** and choose it under "Your own workflow". Write `%prompt%` where the description goes. `%negative%`, `%width%`, `%height%` and `%seed%` work too.
- The downloads come from Hugging Face ([Anima](https://huggingface.co/circlestone-labs/Anima), [BiRefNet](https://huggingface.co/Comfy-Org/BiRefNet)) and are checked before use. Anima's licence allows non-commercial use of the model, read it on its page. BiRefNet is under the MIT licence.
- Your settings are kept in `BepInEx/config/CustomItems.ComfyUI.json`.

## Black and white

Panels, pages and covers can look like printed manga: **Manga dots**, **Light dots**, **Soft grey** or **Only ink**. Choose it for one panel or sticker, for all pictures on a page, or above the page list for the whole book. Speech bubbles and text keep their colours.
Your colour pictures are kept, so **In colour** brings them back at any time.

## Read your book

**Read the book** above the pages shows your book open, the way the game shows it: the cover, the title page, then two pages at a time from right to left, and the back. Use the buttons or the arrow keys, and scroll to zoom in.

## New versions

When the game or `Custom Item Maker.exe` starts, it asks GitHub for the number of the latest version. If yours is older, the game tells you once, and both editors show an **Update now** button.
Press it to download the new version from this mod's GitHub page and put it in place. It is used the next time you start the game. Your items, your own fonts and your settings stay as they are.
`Custom Item Maker.exe` is updated too if you have it. If you do not, it is not added.
Nothing is downloaded or changed by itself. To switch this off, untick "Tell me about new versions" in either editor. Then it does not contact GitHub at all.

## Where custom things are sold

Custom things are sold next to the game's own:

- Goods and cards are in **Order stock** on the shop PC, with the supplier the game would use for them. Suppliers open at their usual shop levels.
- Decorations are in **Furniture > Decoration**, capsule toys in **Gacha**, floors and wallpapers in **Interior**.

Chips at the top of Furniture and Gacha show or hide the game's own things and the custom ones. In Order stock the filters on the left have **Source**, and with packs also **Pack** and **Author**.

Everything custom is also together under the **Custom** tab in **Order stock**, next to the suppliers. It has pages for goods and cards, decorations, capsule toys and sales, and nothing there needs a shop level.
**Sales** lists how many of each custom item you sold, what they took in and what you kept after costs: today, in the last 7 or 28 days, or since the start.

Items with an "Available from day" are locked until that day everywhere.

To change this, close the game and edit `BepInEx/config/doujinshop.customitems.cfg`. All options are on by default.

| Option | What it does |
|---|---|
| `ShowSurfacesInInterior` | Sells custom floors and wallpapers in the **Interior** app. Switched off, the Custom tab has a page for them instead. |
| `ShowDecorInFurniture` | Shows custom decorations in **Furniture > Decoration**, with Vanilla and Custom chips at the top of the list. |
| `ShowCapsulesInGacha` | Shows custom capsule series in the **Gacha** app, with Vanilla and Custom chips at the top of the list. |
| `MergeItemsInBaseTabs` | Shows custom goods and cards in the game's four manufacturer tabs, sorted by type and rating. |
| `ShowCustomTab` | Shows the Custom tab next to the game's manufacturers. |

## Release rushes and sales

Under "Price" in both editors:

- **Release rush**: customers want the item more in its first days in the store. Choose how much and for how many days.
- **Sale**: from the day you choose, the item costs you less to order for some days and more customers want it. It can come back every so many days.

The game tells you on the day a rush or sale begins, and the Sales page shows which ones are on.

## Shop music

Press **Shop music** under the item list and add your own songs as MP3, OGG or WAV. They play in the shop in a mixed order, with the game's own songs or without them, and you can set how loud they are. In the game, **Next song** skips to another one.
The songs are in the `Music` folder of the mod. They stay on your PC and are never put into an exported pack.

## Add an item by hand

1. Copy `Items/example-starlight-courier` and rename the copy. If its `item.json` has an `id`, change that too.
2. Replace `cover.png` with your picture (PNG or JPG).
3. Edit `item.json`.
4. Open **Order stock** on the shop PC and press **Custom**, or restart the game. The item is there, in new and existing saves.

```json
{
  "title": "Starlight Courier",
  "circle": "Example Circle",
  "format": "manga",
  "heat": 0,
  "tags": ["scifi", "romance"],
  "retail": 700
}
```

## Share items, and add items from others

**Export**, in both editors, puts packs into a zip file that you can upload or send. Tick the packs, or single items, and choose where to save the file.
Every pack stays in its own folder. Single items lie in a folder called `Other` in the zip, and are single items again for whoever imports them. **Increment version** raises the version of the packs, for example from 1.0.0 to 1.1.0, in the zip and in your own `pack.json`. The zip is laid out like the game's folder (`BepInEx/plugins/CustomItems/Items/<pack>/`), so others can import it or unzip it right into the game.
Your editable text and uncropped pictures stay out unless you tick the box for them. Only share pictures and models you are allowed to share.

**Import** adds items from a zip file or from a folder. A folder is searched with everything in it. You see the packs and single items that were found and choose what to add. The new items are under **Custom** at once.

- A pack stays together in its own folder. When you already have that pack, new items go into the same folder. Several items without a pack become a pack with the name of the zip.
- If you already have an item with the same ID, you choose: leave yours, replace it (the old one goes to the Recycle Bin), or keep both.
- **Items made with another program** are read as well as possible: a JSON file per item, or one with a list of items, that gives a title and names a picture. If something is missing, such as the type or the rating, the list says what was assumed. Check those items after adding them.
- Folders with only pictures are found too. They become manga, and are only added when you tick them.
- Capsule toys and card sets can only be imported when they were made for this mod.
- Only pictures, 3D models and item details are read. Programs and other files in a pack are ignored.
- Without the editor: unzip a pack made with Export into the game's folder, where `DoujinShopSimulator.exe` is. Packs made before version 1.13 go into the `Items` folder.

With packs in `Items`, the filters on the left in **Order stock** have **Pack** (one pack, or **Other** for the single items) and **Author**. The other pages of the **Custom** tab have a **Pack** button.

## Packs

A pack is a folder of items that belong together. Packs are optional: single items are listed under **Other**. Every folder in `Items` counts as a pack, also those you made before.

- **New pack**, at the top of the item list, asks for a name, who made it, a version and, if you like, a web page where updates are. You can tick items that should go into it.
- **New item** under a pack makes an item in that pack. **New item** under Other makes a single item.
- The pencil beside a pack changes it, adds a folder inside it, or removes it and keeps its items.
- **Move**, at the top of an item, puts it into another pack or folder, or under Other. You can also drag it there in the list. It stays the same item for your saves.

The details are in `pack.json` in the pack's folder:

```json
{
  "name": "My pack",
  "author": "Your name",
  "version": "1.0.0",
  "url": "https://example.com/my-pack"
}
```

`url` is optional.

## Folders and IDs

- Keep your items in as many folders inside `Items` as you like, as deep as you like, for example `Items/My series/Volumes/volume-1`. Every folder with an `item.json` is an item. The item list shows each folder under its own name. Click the name to fold it closed or open; the editors remember it. To sort a large pack, press its pencil and then **Add a folder inside this pack**. Folders can have folders inside them in the same way. A duplicate is saved next to the first one.
- Saves know an item by its **ID**, not by its folder. You can see and change it in the editor under "Item ID". A new item gets one made from its title, and it stays the same when you change the title.
- **If you change the ID, saves see a new item**, and your shop loses what it has of the old one. Best choose it before you first sell the item.
- The folder is named after the title and follows it when you change the title. A folder you named yourself keeps its name. When you change the ID, the folder gets the new ID as its name.
- Items made before version 1.7.0 have no ID of their own yet, and use their folder name. **Save them once in the editor before you rename their folder.** Moving it to another folder is always fine.
- An ID can have small letters, digits, `-` and `_`. Capitals become small letters, and spaces and other signs become `-`.
- Two items cannot have the same ID, and `my-item` and `my_item` count as the same. If you copied a folder by hand, the editor marks both items. Give one of them another ID.
- To switch off everything in a folder, start its name with `_`.

## Files in an item folder

| File | Needed | What it is |
|---|---|---|
| `item.json` | yes | The item's details, see below |
| `cover.png` | yes | The front. It is cropped to the shape of the format. For decorations and keychains it is the picture itself, not cropped |
| `model.glb` | see text | Your own 3D model, for `figure_loose` and `prop`. Also `.vrm`, `.gltf`, `.obj`, `.stl` |
| `back.png`, `spine.png` | no | Back and spine art. Without them they are made from the cover. For a dakimakura and a card set `spine.png` is the picture on the box; for a card set `back.png` is the back of the cards. For a clear file or mouse pad see "Clear files and mouse pads" |
| `pages/1.png, 2.png, ...` | no | Sample pages (manga, doujin, magazine) or screenshots (dvd, game) |
| `pages_en/` | no | English pages, if they differ from the Japanese ones in `pages` |
| `edit/` | no | Made by the editors: your text and the uncropped pictures. Without it the item works, but its text can no longer be changed |
| `skin.png` | no | A full square packaging sheet in the game's own layout. Replaces all the automatic art |

## Fields in item.json

| Field | Needed | What it does |
|---|---|---|
| `format` | yes | See the table of formats |
| `title`, `title_ja` | no | Names. Without a title the folder name is used |
| `circle` | no | The circle, author or maker |
| `heat` | no | Rating: 0 all ages, 1 mild, 2 ecchi, 3 18+, 4 hardcore, 5 extreme. Default 0 |
| `retail`, `wholesale` | no | List price and your cost in yen. Defaults come from format and heat |
| `from_day` | no | The day of the save it is sold from, for example `12`. Without it, it is there from the first day |
| `rush`, `rush_days` | no | A release rush: `"small"`, `"big"` or `"huge"`, and for how many days. Default 7 days |
| `sale_day`, `sale_days` | no | A sale: the day it starts and how many days it lasts. Default 7 days |
| `sale_off`, `sale_every` | no | How many percent less you pay in the sale, and after how many days it comes again |
| `spreads` | no | Where a picture goes across two pages: the first page of each pair, for example `[2, 4]`. The game then joins the two pages at the fold. The first page is the right half, the second one the left half |
| `full_pages` | no | `true` prints the pages of a book over the whole page, without the game's margins and page numbers |
| `tags` | no | What customers look for. Tags the game already uses (romance, comedy, fantasy, scifi, idol, maid, ...) take part in its trends |
| `hype` | no | 0 to 1, how popular it starts out |
| `quality` | no | 0 to 100, default 50 |
| `appeal` | no | Per customer type, 0 to 1, e.g. `{"collector": 0.9, "tourist": 0.2}` |
| `series` | no | Give a product and a cutout the same series, and the cutout helps sell it nearby |
| `height` | no | Height in metres, for decorations and own 3D models. For a floor or wallpaper, the height of one picture before it repeats |
| `model_turn`, `model_tilt` | no | Turns or tips a 3D model, in degrees. Prizes with a model can have them too |
| `look` | no | Decorations: how much they add to the shop's look, 0 to 10. Not for floors and wallpapers |
| `model_from` | no | Use the model of one of the game's products of the same format, e.g. `"goods_file_yukemuri"` or `"fig3d_kimono"` |
| `id` | no | What saves know the item by, letters a to z, digits and dashes. Default is the folder name. **Changing it makes it a different item to your saves** |

## Formats

| `format` | Good cover size |
|---|---|
| `manga` | 1000 x 1422 |
| `doujin`, `magazine` | 1000 x 1412 |
| `goods` | 800 x 1200, clear file 1000 x 1427, mouse pad 1220 x 1000 |
| `keychain` | Any shape, PNG with a transparent background, 1000 or more on the longer side |
| `acrylic_stand` | Any shape, PNG with a transparent background, 1000 or more on the longer side |
| `dvd` | 1000 x 1407 |
| `game` | 1050 x 1500 |
| `tapestry` | 1030 x 1456 |
| `dakimakura` | 1000 x 2400. The box shows its upper part, or `spine.png` (1000 x 1400) when there is one |
| `figure` (boxed) | 1000 x 1455 |
| `figure_loose` | 900 x 1500 |

The game's own rules for ratings still apply: heat 3 needs the 2F 18+ floor, heat 4 and 5 the back room.
A format also needs a shelf that takes it.

### Large pictures

You can use pictures of any size, but larger ones than the game can show do not look better.

- **In the game**, a picture that is too large is made smaller when it is loaded, so it does not fill up the memory. Where the shape does not fit, covers of books, DVDs and the like also lose what would not show. The files stay as they are. This works for items from others and items made by hand too.
- **Pictures you already have**: press **Shrink large pictures** in the editor. It lists the items with picture files that are at least a quarter larger than needed, and makes those files smaller. Nothing is cut off, the proportions stay, and small text stays as readable as the game can show it.
- The originals are kept in a folder `.originals` inside each item, so this frees memory, but no disk space at first. **Bring back the originals** undoes it. Once you are happy with the result, **Delete the kept originals** moves them to the Recycle Bin.
- **In the editor**, a picture you add with a side of more than 2048 pixels is made smaller, and the editor tells you the old and the new size. Covers are also cut to the shape of the item; press **Crop** to choose another part. Posters and other decorations keep their own shape. A pillow keeps 2400 pixels, and floors and wallpapers up to 4096.
- Pages are only made smaller, nothing is cut off them.

## Clear files and mouse pads

These hang in a clear bag with a printed card on top, so they have more than one picture:

| Picture | File | Clear file | Mouse pad |
|---|---|---|---|
| Cover | `cover.png` | The front of the file | The pad |
| Back | `back.png` | The back of the file | The back of the card. The underside of the pad is plain rubber |
| Card on top | `spine.png` | The front of the card, 1000 x 225 | The front of the card, 1000 x 206 |

Without a card picture, a card with the title in the colour of the cover is made for you.

## Keychains

A `keychain` is an acrylic charm made from `cover.png`, in the same kind of pack as the game's own keychains.

- The charm is cut along the edge of the picture, with a thin white border and a margin of clear acrylic. Empty space around the picture does not matter.
- The hole for the ring is placed by itself, near the middle at the top.
- See-through gaps inside the picture stay clear. Loose parts, like a floating heart, are held by the acrylic. Parts very far from the rest are left out.
- The card shows `title_ja`, or `title` if there is none, in the picture's main colour.
- A picture without a transparent background becomes a rectangle.

## Acrylic stands

An `acrylic_stand` item (also written `stand`) is a shelf acrylic stand, sold as goods like the game's own stands. It takes the game's stand — base, bag, header card and sticker — and puts your `cover.png` on the charm.

- The charm is cut along the edge of the picture, like a keychain but without the hole for the ring.
- The picture rectangle, the name band and the name sticker on the bag are repainted in the picture's main colour, with `title_ja` in white, and `retail` on the price box.
- A picture without a transparent background becomes a rectangle.

## Capsule toys

A `gacha` item is a series of prizes for the capsule machines. Order it under **Custom**, **Capsule toys**, or find it in the game's own **Gacha** app when `ShowCapsulesInGacha` is on. Open the carton and load a machine.

```json
{
  "title": "Lucky Cats",
  "circle": "Cat Works",
  "format": "gacha",
  "kind": "keychain",
  "price": 300,
  "prizes": [
    { "no": 1, "name": "Red cat" },
    { "no": 2, "name": "Blue cat" },
    { "no": 3, "name": "Gold cat", "secret": true }
  ]
}
```

| `kind` | What is in the capsules | Pictures |
|---|---|---|
| `keychain` | Acrylic keychains | PNG with a transparent background |
| `strap` | Phone straps | PNG with a transparent background |
| `acst` | Acrylic stands | PNG with a transparent background |
| `badge` | Can badges | Any, the middle is used |
| `minifig` | Small figures | A 3D model for each. A prize with only a picture becomes an acrylic stand |

- The pictures are `prizes/1.png`, `prizes/2.png` and so on, the models `prizes/1.glb` and so on.
- `price` is one turn: 200, 300, 400 or 500. You pay half of it per capsule.
- `header.png` (1024 x 1024) is the card in the machine's window. Without it the first prize is shown. The editor draws one.
- A `secret` prize is rarer and not shown. `weight` sets the odds of a prize by hand, compared with the others.
- Straps, keychains and stands are cut in one piece, so parts that do not touch the rest are left out.
- Keep a prize's `no` once you have used it: your save knows it by that number.

## Card sets

A `card_set` item is a set for YOIBANA, the card game. Its booster packs and boxes are under **Custom** from the first day, or from the day you choose.
You can sell them or open them. The cards go in the binder, sell as singles and work in decks and duels.

```json
{
  "title": "Moonlit Cats",
  "format": "card_set",
  "code": "MC01",
  "retail": 660,
  "cards": [
    { "no": 1, "name": "Alley Cat", "rarity": "C", "element": "moon" },
    { "no": 2, "name": "Roof Queen", "rarity": "UR", "element": "ember", "cost": 5, "attack": 8, "health": 9, "flavor": "It only naps on roofs." }
  ]
}
```

| Field of a card | What it does |
|---|---|
| `no` | 1 to 999. Its picture is `cards/<no>.png` or `.jpg`, 756 x 1056. Keep it once you have used it |
| `name`, `name_ja` | Names |
| `rarity` | `C`, `UC`, `R`, `SR`, `UR` or `SEC` |
| `element` | `moon`, `ember`, `tide`, `thorn` or `shade` |
| `cost`, `attack`, `health` | For duels. Without them they come from the rarity |
| `flavor`, `flavor_ja` | Text for the card |
| `value`, `foil_value` | What a single is worth in yen. Without them they come from the rarity |

- A set needs at least 5 cards, because a pack holds 5. A deck is 20 cards, with at most two of each, and one of each `UR` and `SEC`.
- `retail` is one pack. A box holds 20 packs.
- By hand, the mod shows your pictures as they are. The editor draws the frame, name and numbers onto them. Tick "My pictures are finished cards" if they already have that.
- `pack.png` (832 x 1324) and `box.png` (1580 x 960) are the fronts of the pack and the box. Without them a card is used. The editor draws them.
- `back.png` is the back of every card in the set. Without it the game's own card back is used.
- If a set has no cards of a rarity, the next lower one takes its place in the packs.
- Every rarity but `SEC` also comes as a foil.
- The game counts all card packs as at least mild (heat 1).

## Decorations

These are sold under **Custom**, **Decorations**, and also appear in **Furniture > Decoration** when `ShowDecorInFurniture` is on. `retail` is their price.

| `format` | What it is | Usual height | Price |
|---|---|---|---|
| `poster_framed` | Framed poster on a wall | 0.77 m | 2400 |
| `poster` | Poster taped to a wall | 0.77 m | 800 |
| `poster_hanging` | Two-sided poster from the ceiling | 0.65 m | 1800 |
| `cutout` | Cardboard cutout on a base | 1.70 m | 12000 |
| `floor_sticker` | Sticker on the floor | 0.60 m | 600 |
| `prop` | Your own 3D model on the floor | 0.80 m | 9000 |
| `floor` | The floor of a whole room | 1.00 m | 20000 |
| `wallpaper` | All walls of a room | 1.00 m | 15000 |

Cutouts and floor stickers are cut along the edge of a PNG with a see-through background. Separate small
pieces are dropped. Heat 2 and up only goes in 18+ areas. For a `prop`, `cover.png` is just its picture in the store.

## Floors and wallpapers

- `cover.png` repeats over the whole floor or all walls. A seamless texture works best, because then no edges show.
- `height` is how tall one picture is in the shop, up to 4 metres. The width follows from the picture's shape. Walls are about 2.75 m high, so a wallpaper with a height of 2.75 goes from the floor to the ceiling. On the 1F, posters cover the top 50 cm.
- Buy them in the game's own **Interior** app. Choose the room, then floor or walls. You pay once, use it in every room you have, and can switch back for free.

## 3D models

- **GLB** is best. VRM, glTF, OBJ (with its .mtl and textures next to it) and STL work too.
- FBX, BLEND, PMX and others: open them in Blender and export as GLB, without compression.
- **Choose the front:** turn the model in the preview until you see its front, then press "This side is the front". That side faces the customer. The Turn slider is for fine changes, and "Tip it over" is for models that lie down.
- Models are shown in the pose they were saved in. There is no animation.
- The colour texture is used, and the normal map unless the material is see-through. Glass and glow are not. Textures must be PNG or JPG.
- Figures can be up to 0.4 m high and 0.3 m wide, props 2.3 m high. Larger models are made smaller.

## Good to know

- To switch an item off, press "Switch off" in the editor, or start its folder name with `_`.
- If you delete an item, its shelved copies are gone the next time you load, and any boxes of it stay behind as useless boxes. Sell or bin them first. The rest of the save is fine.
- `figure_loose` without `model_from` or a model file is a flat stand-up of your cover.
- If you delete a capsule series, machines that hold it stand still until you load another series, and its cartons stay behind as useless boxes. If you delete a card set, its packs, boxes and cards are gone.
- If you delete a decoration, the ones in your shop are gone the next time you load.
- If you delete a floor or wallpaper, the rooms that had it get the shop's own look back the next time you load. If you add it again later, you have to buy it again.
- With the mosaic setting on, the game shows pages of heat 2+ items only if there is a `1_mosaic.png` next to `1.png`.
- If an item does not appear, `BepInEx/LogOutput.log` says why (search for "Custom Items").
- The first start after adding many items takes longer: their finished textures are made once and kept in `BepInEx/cache/CustomItems`, about 3.5 MB per item. Meanwhile the loading screen says how far it is. You can delete that folder at any time; it is made again.
- The source is in `source`. `build.bat` rebuilds it with the .NET SDK.
- To run the game without mods, rename `winhttp.dll` in the game folder.

## Build it yourself

You need the .NET SDK and the game with BepInEx installed. The code has to be in `BepInEx/plugins/CustomItems` in the game folder,
because it is built against the game's own files, which are not included here. Then run `source/build.bat` for the mod
and `source/ItemMaker/build.bat` for Custom Item Maker.

The fonts in `Fonts` are under the SIL Open Font License, see `Fonts/LICENSES.txt`.

This is an unofficial fan-made mod, not connected to the makers of the game.
