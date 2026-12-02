# Panel 4 street plate: the notch in the reader's wall behind the hanging lantern (2 Dec 2026)

Found by a sweep of every street plate for see-through notches after the owner's Panel 3 report (2 Dec: "is this
intentionally broken ... it should be resolved using chatgpt images or google flow"). The plate
(Art/HeroFrame/Panel4/L4.png) still held the leftovers of a lantern lifted out into its own sprite (S_lantern, which
WindSway swings): a V notch cut into the wall's top under the bracket's end, no coping over it, a flat smear with no
plaster texture below, and a faint see-through ghost of the lantern in the sky. At rest the lantern hides most of it;
a gust shows it. Not from the 2 Dec session.

1. notch_input.png: plate crop x 2236..3260, y 359..1127 (1024x768, 4:3), see-through areas flat sky blue.
2. notch_chatgpt_1.png: the owner's ChatGPT (GPT-6.2, thinking High), one edit request: carry the square limestone
   coping across the gap with the wall's rise, the same cracked ochre plaster below, plain sky above, nothing added.
   It redrew the bracket's end as a scroll; that end sits behind the lantern sprite's own bar cap.
3. composite.py: aligned at scale 1.0, shift 0,0 (searched 0.98..1.03, +-16 px on the untouched wall); a soft rounded
   wall patch (x 450..680, y 362..600, 36 px feather) and the sky above it take the repaint; the repaint's coping sets
   the wall's top; the bracket's own iron from its bar end (x >= 600) is kept; the ghost and a pale-blue opaque
   fragment of the old lantern's top go clear; the normal map gets the wall's own normal there.
   pad4.json "done" and ArtDirection/work/living marks carried to the new hashes (Panel 3 too, missed in cc01cbee).
