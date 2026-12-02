# Panel 3 street plate: the hole between the scribe's building and the little tower (2 Dec 2026)

Owner, 2 Dec: "look at the building itself its half burnt ... should be resolved using chatgpt images or google flow".
The plate (Art/HeroFrame/Panel3/L4.png) had a V-shaped see-through notch from the scribe's eave down to the vines'
roots and a soft, ragged left edge on the tower: the far aqueduct showed through the middle of the street.
Not from the 2 Dec session (the region is identical in 671af13b).

1. gap_input.png: plate crop x 640..1408, y 560..1072 (768x512, 3:2), see-through areas flat sky blue, the hole magenta.
2. gap_chatgpt_1.png: the owner's ChatGPT (GPT-6.2, thinking High), one edit request (prompt in the session log:
   paint only the magenta as a limestone wall with a terracotta coping, vines kept over it, everything else unchanged).
   It recomposed the frame, so only the region is taken.
3. composite.py: region = every see-through or fringe pixel (alpha < 0.999) between the scribe's tall block and the
   tower's corner; the repaint's own coping sets the wall top (its sky stayed within 0.03 of the flat blue); original
   pixels kept over the repaint by their alpha (vine and roof edges); the normal map gets the tower face's normal there.
   Result: 0 partly see-through pixels left in the junction.
