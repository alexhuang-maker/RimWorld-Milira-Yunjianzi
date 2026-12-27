# 云间子技能图标

角色身上能施放的招式，包括穿戴法宝后出现的指令，沿用唤剑、巽令和排浪的完整人物插画。每张保留银青方框、四角装饰、深蓝圆底、白发尖耳、额冠与青色悬环。用施法动作表现效果，留出右上状态与底部名称的位置。制作和背包界面继续使用法宝本身的图标。问道录、灵宝鉴与丹匣为导航入口。

用内置 imagegen 生成三张图集。原稿与本文件同目录。安装 @napi-rs/canvas 后在此目录运行 `node export-skills.cjs`，按左上、右上、左下、右下导出 512 × 512 的完整方图。运行 `node export.cjs` 可同时导出建筑和菜单贴图。实机比对正常与冷却灰显两种状态。

## 通用提示词

下列各组均接在这段提示词之后。各组按所列顺序引用游戏内现有素材，路径相对于 Content/Textures/Yunjianzi。

Use case: stylized-concept. Edit the provided game art INTO A SINGLE SQUARE PRODUCTION SPRITE ATLAS with four new illustrated ability panels: strict 2x2 grid, four equally sized square tiles, perfectly abutting at horizontal and vertical midlines, no gutters, no padding, no outer margin, no captions. The supplied framed skill images are STYLE, CHARACTER AND FRAME REFERENCES from the same original game mod. Keep this exact ornate slim pale silver/cyan square border with feathered diamond corners and four cyan diamond studs at the midpoint of every side, and double thin concentric circle on a smooth deep midnight navy background PER TILE. Preserve a whole border independently on EVERY panel — absolutely no image cropped at the outer edge and no combined frame around the sheet. Full bleed, opaque. 
Inside EVERY frame draw the EXACT same Yunjianzi chibi heroine, in NEW poses. Stay on model as in reference images: tiny body 2.3 heads tall, very large head, short pointed elf ears, long flowing pure silver-white hair with cool blue shaded tips, big vivid turquoise eyes, white layered daoist coat with navy and teal panels and fine gold trims, turquoise jewel at belt, the same delicate small golden V tiara with diamond-shaped ice-blue gem on her forehead. A single thin slanted cyan glowing broken-ellipse halo floats above her hair in every scene. No wings. Polished hand inked anime cel art, crisp dark contours, luminous gradients only on magic, preserve the exact palette and strong simple silhouette of the source sprites. Very few sparkles. No extraneous props. The character must be large (60–72% of tile height), a clear face plus one boldly legible spell action per tile at 70 pixels. Different silhouette and gesture for each. NOTHING crosses from one panel into another. No typography, numbers, glyphs, logos or letters anywhere. Reserve top right corner and bottom edge of EACH tile for in-game status overlays, keeping major subjects in the inner circle.

## Personal

灵力调度（SpiritTransfer）、三曜归墟（ThreeStars）、强行出关（LeaveRetreat）、驻地休整（RestCamp）

参考图依次为`UI/Abilities/WaterWave.png`、`UI/Abilities/WindOrder.png`、`UI/Abilities/SummonZhuxie.png`、`UI/Abilities/FireVolley.png`。

这一组的通用段使用 “All four supplied images” 指代四张技能参考图。

Top left: Mana routing. A centered, front-facing serene heroine with eyes open balancing a very luminous jade green sphere over her cupped palms. Two LARGE mint-green crescent light currents curve in opposite directions around her torso and orb, making a dynamic S-shaped exchange of energy. Face above the orb, clearly visible. No arrows.
Top right: Three stellar rays. Fierce heroine at RIGHT facing left, commanding with a firm outstretched arm. On the LEFT of her head is a single floating tilted gold and turquoise celestial mechanism, like an astrolabe encircling three blazing white four-pointed stars arranged in a triangle. It shoots THREE thick cyan-white parallel laser streaks diagonally down-left. Emphasize the three beams. Show her entire face.
Bottom left: Breaking out of meditation. Heroine strides straight forward from the dark gap between a pair of tall ancient Chinese vermilion temple doors violently thrust open with her palms. A bold burst of warm amber and vermilion energy arcs around her feet, loose white sleeves billowing. Determined alert expression. Clear silhouette of the open doors, no weapons.
Bottom right: Camp respite. Sleepy heroine in the lower right, eyes peacefully closed leaning her cheek against folded hands resting on one knee, sitting comfortably, beneath a single bright honey-gold crescent moon in the upper left. A small silhouette of a softly lit traditional Chinese pavilion and misty blue hills behind her, calm night scene, no tent. No letters.

## Vows

十愿齐应（TenWishes）、易位应愿（WishExchange）、借众愿（WishMend）。右下格为倾火初稿，导出时跳过。

参考图依次为`UI/Abilities/HolyGuard.png`、`UI/Abilities/GreatWish.png`、`UI/Abilities/FireVolley.png`、`Mingsheng/Necklace.png`、`Suiming/Gourd.png`。

The first three images are the source style and character guide. Images 4 and 5 are prop references ONLY: the winged gold necklace in the first three panels, and the ivory red-cord calabash in the last panel. Interpret them in the same cel-art style as the heroine. 
Top left: 'Ten wishes answered', a brilliant holy attack. Front-facing determined heroine with her open arms spread wide, a blazing golden diamond at her chest, a grand fan of golden white arcane light beams bursting from ten floating small golden stars in a semicircle around and above her like a radiant sunrise. Emphasize a symmetric, golden wing-shaped burst. Do not depict a lotus here.
Top right: 'Exchanging places'. Heroine at left looking back over shoulder, beside one simple faceless blue ally silhouette at right, golden and blue light ribbons sweeping in opposite directions around them in two crossing arcs to show a position swap. A dynamic diagonal X of light, two clearly distinct figures. 
Bottom left: 'Borrow others’ prayers to heal'. Calm heroine at right facing left gracefully cradles a luminous large mint-green PLUS sign of healing just above her outstretched hands, small golden feather-shaped wisps and flowing gold trails from different directions converge into that green light. The healing sign is made of pure light, golden aura, uncluttered, her eyes gently closed. 
Bottom right: 'Pour fire'. Dynamic confident heroine at left directing the floating open ivory Chinese double-lobed wine gourd in image 5 in mid-air at right, uncorked, tilted mouth DOWN, its red ties fluttering as it pours a wide torrent of bright orange living flame in a spiral across the bottom of the tile. Prominent gourd and clear downward fire stream. Keep the face completely visible.

## GourdPour

葫芦倾火。悬停时显示「栖霞葫芦·倾火」。取 Vows 右下格初稿与 Suiming/Gourd.png 作为参考，修正为倒转的单口葫芦，单独导出。本次单图修正使用下方完整提示词。

Use case: stylized-concept. An extremely precise local object correction in an existing square game ability icon. IMAGE 1 is the EDIT TARGET. IMAGE 2 is ONLY an object design reference for the ivory Chinese calabash. Keep image 1's square edge-to-edge framing and precisely preserve the whole character, face, pose, cyan hovering loop above her head, the midnight blue background, the ornate square silver frame with all four cyan diamond corners and all four small cyan diamond studs at side midpoints and the flowing river of flame in the lower third. 
Correct ONLY the floating object in the upper right. Remove the current two-mouthed jar AND flying stopper. Replace with the distinctive Chinese DOUBLE-LOBED bottle gourd from IMAGE 2. Turn it upside down and tilt so the single short open neck of the SMALLER bulb points DOWN-LEFT and pours directly into the existing flame stream. The LARGER closed round bulb is at TOP RIGHT, smooth, round and fully sealed. Strong glossy ivory figure-eight silhouette, two connected clearly round chambers, dark red bow and red ribbon streamers tied at pinched waist, little flame motif on big lobe. There is EXACTLY ONE mouth, at lower left only, where the fire comes out. No openings on the upper end, no cork, no extra pieces, no extra objects. Keep style of IMAGE 1 with black anime ink outline and bright bold cel shading. No other changes. A single full-bleed opaque square game skill icon, no text or lettering, no padding.

## Tides

一铎横秋（WindWard）、收铎（WindRiposte）、召唤水灵（CallWaters）、水灵起浪（SpiritSurge）

参考图依次为`UI/Abilities/WaterWave.png`、`UI/Abilities/WindOrder.png`、`Yinxun/Bell.png`、`Lianyan/Spirit_south.png`、`Lianyan/Jade.png`。

The first two reference images are the source style and character guide. Image 3 (small bronze Chinese bell with pale green ribbons) is prop reference ONLY for top row. Images 4 and 5 (turquoise water spirit with horns and tail made of water; blue ring-shaped jade) are creature and prop references ONLY for bottom row. 
Top left: 'Wind ward'. The heroine is on the LEFT looking right with open palm out defensively. On the right a prominent bronze Chinese bell like ref 3 floating vertically emits a curved upright mint green shield of rushing wind between her and a few bright deflected small projectiles. Soft white and pale jade green. Show the bell and barrier clearly.
Top right: 'Wind riposte'. The heroine charging from RIGHT to LEFT casts a very large luminous sharp, curved, sickle-shaped green wind slash toward the left with a strong diagonal force while holding the bronze handbell by its top ring in her other hand. Streaming ribbons and hair to right. One bold emerald crescent blade, no shield.
Bottom left: 'Call water spirits'. Front-facing calm heroine at center raises a glowing dark-blue jade ring pendant like reference 5, summoning THREE friendly little aqua dragon spirits as in image 4 with sharp horned sleek heads and tails made of water around her in three distinct little blue pools, one front and one at each side of her. Show the three teal spirit faces. 
Bottom right: 'Command the spirits to surge'. Smaller heroine behind on LEFT urgently pointing to the RIGHT rides a HUGE diagonal breaking wave in deep cobalt blue and sparkling white spray with one prominent translucent sea-dragon head (like the one in ref 4) emerging from its foamy crest. Emphasize movement powerfully to right, distinct from the symmetric water summons.
