# 建筑指令与菜单入口

当前只导出建筑指令和问道录、灵宝鉴、丹匣的菜单图。Commands 左下格与 Actions 四格为旧稿，人物技能已换用 [技能图集](Skills.md)。

内置 image_gen，以 UI/Abilities/RoomZither.png 为风格参考，生成透明图集。用 node export.cjs 导出按钮贴图，需要 @napi-rs/canvas。

Use case stylized-concept. Make ONE production game sprite atlas containing nine original compact toolbar icons for a Chinese xianxia colony simulation, on a genuinely transparent square canvas. Reference image is an example of the cel shading, jade and gold materials and crisp outline ONLY. Do not repeat the instrument. 
STRICT GRID: divide square into an invisible 3 by 3 grid of nine equal square cells. One isolated freestanding symbol centered in each cell at same size, each icon takes up about 78% of its cell. Clear wide transparent gutters on all sides; nothing crosses the grid. Absolutely no text or letters, no background, no boxes, no grid lines, no frames, no check marks, no numbers, no cast shadows, no confetti. 
These must read at 35 to 64 pixels. Bold silhouettes, thick clean dark brown outer contour and light honey highlights, clear high-contrast blocks of color, only a few strong details, richly colored but simple 2-3 tone cel shading. Each symbol is a distinctive, graphic hand-painted UI glyph. 
Top row, from left to right: 
1. A closed Chinese hand scroll of golden ivory paper with two broad jade green roller ends tied with a wide vermilion silk ribbon, tilted diagonally. No writing.
2. An ancient Chinese round bronze hand mirror with a polished bright pale turquoise reflective face, thick dark gold ornamental rim with four little studs, short jade handle angled down right, red tassel. No words.
3. A small open dark teal and gold medicine box with a red velvet interior and three big colored round elixir pills (red, mint and gold) visible inside.
Middle row, left to right:
4. An alchemical fire offering symbol, simple pale ivory cartoon skull nestled in low warm orange and red flames. No gore.
5. Immediate refuel: a stout golden brass metal scoop holding three dark red incandescent charcoal lumps, and ONE bold lemon-gold plus sign, unmistakable and simple.
6. Accelerate alchemy: a large single twisting vermilion flame with bright yellow center, two white forward-pointing chevrons across the middle. No skull here. 
Bottom row, left to right:
7. Transfer qi: brilliant round turquoise jade pearl orb with two thick opposing golden curved arrows flowing around it.
8. Rain to extinguish flames: bold pale cyan Chinese curling cloud, three large deep blue water drops falling down onto ONE tiny orange flame.
9. Home overview: a small red Chinese pavilion with sweeping jade green tiled roof on a folded golden paper map.
Keep all silhouettes separated and equally sized, simple and immediately recognizable.

## 三曜归墟、十愿齐应、强行出关与驻地休整

内置 image_gen，以 UI/Abilities/RoomZither.png 为风格参考。图集保留为 Actions.png。

Use case: stylized-concept. A single transparent game sprite sheet of FOUR independent action symbols in a strict 2 by 2 grid. Match the style of this example icon (strong cel shading, curved jade and gilt forms, thick, crisp espresso outline). The example is STYLE reference only, no zither. An invisible 2x2 grid, square canvas, centered one icon in each quadrant with completely transparent gutters (at least 12 percent of canvas around the middle axes). Four balanced, compact shapes, each occupies about 80 percent of its quadrant. Each graphic is drawn for very small game toolbar display, so make big shapes with aggressive value contrast, thick outlines, almost no minor detail, limited visual clutter. 
Upper LEFT: celestial barrage. A large dark blue circular disk representing a black hole with a bright cyan and gold swirling rim of magical power; THREE prominent glowing four-point ivory stars arranged in a triangle inside, three parallel straight gold light rays shooting out from it towards the lower left. Very readable arcade spell. 
Upper RIGHT: ten sacred wishes. A beautiful single open glowing golden lotus with large petals, a broad ivory golden star of light hovering right over its center, a couple of deep red curved accent petals. No hands.
Lower LEFT: break meditation. A bright old Chinese vermilion double-door with a gold arched frame forced apart, one large GOLD arrow emerging out of the door pointing diagonally to the right and forward. No people.
Lower RIGHT: quiet respite, one small cream and jade canvas tent with a golden crescent moon hanging above, a single tiny pine beside the tent. No text. 
No typography, text, numbers, icons inside frames, no badges, no backgrounds, no outlines of cells, no scenery, no cast shadows, no watermarks. Perfectly transparent background.
