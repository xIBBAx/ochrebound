# Mountain clouds & valley mist sprites (tools/art/mountain_clouds.py), 2 Dec 2026

| asset | tool | source | extracted outputs (`Resources/Atmosphere/`) |
|---|---|---|---|
| `mountain_clouds_sheet_1.png` | ChatGPT GPT-6.2, thinking High | 4-row painterly gouache sheet on pure `#000000` black (rows 1 & 3 skipped as they contained mountain/tree silhouettes; only pure cloud rows 2 & 4 kept) | `mtn_cumulus.png` (1024x164), `mtn_wisp_broken.png` (960x116) |
| `mountain_clouds_sheet_2.png` | ChatGPT GPT-6.2, thinking High | 4-row pure mist/fog/orographic cloud sheet on pure `#000000` black (zero terrain/trees) | `mtn_valley_veil.png` (1024x128), `mtn_ridge_scarf.png` (1024x156), `mtn_cirrus.png` (960x128), `mtn_fog_bank.png` (1024x152) |

Extraction (`tools/art/mountain_clouds.py`): luminance alpha against pure `#000000` black, local colour-bleed
unpremultiplication + optical scatter floor lift so zero dark fringe ever appears over bright sky or distant slate
mountains. Source aspect ratios preserved strictly (uniform resize only; multiples of 4 for WebGL compression).
