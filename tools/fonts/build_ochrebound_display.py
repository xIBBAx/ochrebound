#!/usr/bin/env python3
"""Cut Ochrebound Display from original coordinates. SPDX-License-Identifier: MIT.

Run with fonttools[woff]. No donor font or machine-specific font files. All
measurements are em thousandths, y up. An aperture is marked with a leading
minus. Shared punches are the pier, the pointed tittle and two inclined bowls.
The Presshouse wordmark is drawn from the *compiled* quadratic outlines.
"""
from pathlib import Path

from fontTools.agl import UV2AGL
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.areaPen import AreaPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import RecordingPen
from fontTools.pens.reverseContourPen import ReverseContourPen
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.svgLib.path import parse_path
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / "tools/web/menu"
UNITY = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts"
REGULAR, ITALIC = {}, {}
KERN = {
    "OC": -17, "CH": -23, "RE": -12, "BO": -18, "UN": -28, "ND": -25,
    "WA": -69, "ST": -33, "SO": -16, "OP": -19, "HR": -29, "EB": -21,
    "OU": -23, "AR": -13, "AV": -79, "VA": -68, "TA": -55, "AT": -53,
    "TO": -36, "TE": -11, "ER": -14, "RY": -55, "HA": -12,
    "QU": -18, "Wa": -66, "We": -58, "Wo": -58, "St": -13, "Ch": -16,
    "So": -17, "Fo": -41, "Fi": -25, "Op": -13, "To": -62, "Tr": -48,
    "Tu": -50, "Ot": -8, "Va": -69, "Yo": -66, "Ta": -63, "Te": -58,
    "ry": -17, "ra": -12, "rd": -16, "ro": -16, "rt": -9, "ve": -13,
    "vo": -16, "va": -16, "yo": -10, "de": -8, "te": -9, "tt": -9,
    "fa": -17, "ff": -10, "la": -5, "Th": -18, "Pa": -22, "Gu": -9,
}


def cut(char, width, *shapes):
    assert char not in REGULAR
    REGULAR[char] = width, shapes


def lean(char, width, *shapes):
    ITALIC[char] = width, shapes


def place(x, y, path, sx=1, sy=1):
    return path, (sx, 0, 0, sy, x, y)


# Slightly asymmetric joints. The chisel runs out a little farther to the right.
PIER = ("M17 691 Q139 686 263 694 L262 670 Q191 665 190 615 L188 97 "
        "Q188 29 269 23 L270 -1 Q146 5 14 -2 L15 21 Q88 30 88 89 "
        "L90 605 Q90 662 15 669 Z")
LOW = ("M23 421 Q98 434 159 475 L168 469 L166 90 Q166 29 230 22 L230 -2 "
       "Q124 4 19 -2 L19 20 Q80 27 80 81 L80 360 Q81 395 23 403 Z")
TALL = ("M21 679 Q108 699 166 734 L174 727 L169 89 Q169 28 237 22 L237 -1 "
        "Q133 4 21 -2 L21 20 Q83 28 83 79 L83 612 Q83 656 22 661 Z")
POINT = "M-51 2 Q-33 43 0 55 Q39 40 53 0 Q31 -40 1 -52 Q-33 -42 -51 2 Z"
OUT = "M404 710 C612 712 763 561 763 361 C763 122 591 -16 383 -16 C162 -16 29 145 29 340 C29 566 195 705 404 710 Z"
IN = "-M370 671 C215 672 140 544 144 369 C148 167 264 21 418 23 C574 25 652 151 648 327 C643 525 538 670 370 671 Z"
O = "M267 472 C402 474 493 375 493 242 C493 92 389 -12 248 -12 C112 -12 22 89 22 220 C22 364 121 469 267 472 Z"
EYE = "-M246 440 C162 440 115 353 118 251 C121 126 179 18 271 20 C363 21 401 103 398 208 C395 338 334 441 246 440 Z"
SHOULDER = ("M134 338 C198 426 272 469 345 469 C441 469 478 409 478 312 L478 77 "
            "Q478 27 539 20 L540 -2 Q436 4 335 -1 L335 21 Q392 27 392 81 L392 294 "
            "C392 374 361 409 297 408 Q218 405 154 305 Z")
BOWL = ("M135 400 Q213 469 304 473 C439 476 511 371 511 252 C511 86 383 -13 249 -13 "
        "Q177 -11 127 18 L139 77 Q193 24 271 23 C368 23 415 111 413 220 "
        "C410 345 352 420 260 420 Q201 419 149 367 Z")
ROUND = ("M395 51 Q330 -11 236 -11 C112 -11 26 78 26 212 C26 366 144 473 283 473 "
         "Q350 473 413 442 L408 386 Q348 437 278 437 C177 437 118 359 122 242 "
         "C126 122 187 43 280 42 Q340 43 396 88 Z")

# Capitals. Large counters, broad undersides and the cut-back foot on R.
cut("O", 792, OUT, IN)
cut("C", 712, "M648 663 L668 484 L638 481 C608 604 524 673 391 671 C223 670 136 537 145 352 C155 150 275 25 417 24 C541 23 621 97 668 222 L695 212 L650 53 Q543 -13 390 -14 C153 -16 28 147 29 337 C30 570 198 711 423 710 Q535 711 648 663Z")
cut("H", 806, PIER, place(526, 0, PIER), "M155 369 Q402 362 644 372 L644 321 Q406 328 151 322Z")
cut("R", 691, PIER,
    "M121 691 C241 691 279 701 350 701 C513 701 601 643 600 527 C599 428 527 367 414 338 Q494 207 592 98 Q654 28 705 16 L704 -5 C555 -23 519 19 467 85 L319 305 Q299 332 171 324 L171 360 Q263 352 333 366 C431 386 486 439 484 517 C482 616 415 666 298 664 L160 660Z")
cut("E", 628, PIER, "M149 690 Q391 685 548 697 L567 540 L542 534 Q517 652 392 651 L157 650Z",
    "M156 360 L360 362 Q427 363 436 449 L461 450 L457 235 L433 234 Q421 318 359 318 L155 318Z",
    "M153 93 Q194 34 307 37 L398 39 C503 41 545 89 581 188 L607 180 L564 -3 Q347 3 147 1Z")
cut("B", 659, PIER,
    "M146 689 Q237 699 322 698 C490 702 571 649 574 547 Q574 424 423 376 C552 361 625 297 625 197 C625 66 505 -2 316 0 L148 0 L159 85 Q167 32 297 34 C448 34 513 95 511 196 C510 311 403 350 276 350 L139 349 L138 383 Q257 380 324 390 C419 403 469 451 465 541 C462 625 395 672 287 661 L148 650 Z")
cut("U", 758, "M9 692 Q130 686 259 694 L259 669 Q187 665 187 602 L187 283 C187 92 274 43 394 43 C543 43 604 140 604 281 L602 560 Q602 662 512 669 L512 693 Q617 685 737 692 L737 669 Q655 662 654 570 L651 254 C650 89 553 -14 367 -14 C166 -14 82 78 82 247 L85 606 Q85 660 10 669 Z")
cut("N", 778, "M13 694 L188 692 L622 181 L618 540 C617 640 604 660 520 670 L520 693 Q638 687 762 693 L762 670 Q675 661 672 577 L664 -12 L640 -13 L145 577 L150 145 C151 56 165 32 246 23 L246 -1 Q137 4 14 -2 L14 22 Q95 31 97 121 L104 602 Q85 662 13 671Z")
cut("D", 768, PIER, "M151 690 C300 692 317 698 373 696 C585 692 741 578 740 370 C739 128 564 -5 320 -1 L148 0 L165 95 Q196 33 327 37 C520 43 627 165 624 350 C621 547 509 666 304 659 Q230 658 155 649 Z")
cut("A", 725, "M370 714 L389 716 L636 97 Q660 35 725 22 L726 -2 Q604 4 464 -1 L464 23 Q553 28 526 101 L361 551 L188 108 Q158 29 260 22 L260 0 Q139 4 17 -2 L17 21 Q86 31 118 102 Z",
    "M211 274 L499 274 L516 230 L194 230Z")
cut("W", 1034, "M0 692 Q115 687 238 693 L237 670 Q163 663 190 583 L346 150 L500 516 L466 606 Q442 660 384 670 L384 693 Q501 687 624 693 L624 670 Q548 661 582 576 L740 145 L890 570 Q921 656 830 669 L830 694 Q943 686 1031 694 L1030 670 Q978 660 948 584 L717 -17 L690 -14 L523 457 L327 -14 L300 -15 L77 595 Q53 662 0 669Z")
cut("S", 552, "M454 654 L470 510 L444 506 C416 624 344 676 255 673 C179 671 132 622 133 557 C135 466 245 426 338 371 C440 311 510 269 509 165 C507 46 386 -17 261 -15 Q144 -15 60 29 L35 199 L61 205 C95 77 172 23 271 22 C355 21 413 63 413 136 C413 223 334 254 221 319 C95 391 42 442 45 536 C49 645 153 710 277 709 Q372 708 454 654Z")
cut("T", 699, place(211, 0, PIER),
    "M44 718 Q69 690 116 690 L585 690 Q637 692 654 718 L674 715 L666 526 L641 523 Q631 650 519 648 L172 647 Q68 644 39 526 L13 528 L24 716Z")
cut("I", 286, PIER)
cut("L", 607, PIER, "M155 98 Q184 32 299 37 L374 39 Q521 41 566 195 L592 190 L547 -2 L154 1Z")
cut("F", 586, PIER, "M143 689 Q374 685 538 698 L554 536 L529 533 Q503 650 382 649 L150 648Z",
    "M142 358 L344 359 Q419 361 425 451 L452 451 L449 225 L425 225 Q418 317 346 317 L153 317Z")
cut("P", 602, PIER, "M134 690 C347 702 573 738 572 519 C571 377 450 292 235 326 L233 354 C403 341 463 415 463 515 C463 626 390 675 176 655Z")
cut("Q", 810, OUT, IN, "M319 24 C489 -60 599 -250 831 -111 L828 -90 C629 -164 561 25 404 67Z")
cut("G", 774, "M674 654 L686 485 L660 482 Q606 673 404 672 C222 670 138 532 144 352 C151 144 270 24 423 24 Q531 23 578 73 L579 205 Q582 275 478 282 L479 304 Q609 300 751 305 L751 282 Q683 278 682 225 L681 61 Q572 -12 396 -14 C171 -16 27 136 28 337 C29 563 194 710 422 710 Q562 711 674 654Z")
cut("V", 731, "M0 692 Q122 687 265 693 L265 668 Q173 657 208 569 L399 140 L573 563 Q614 663 514 669 L514 693 Q631 688 731 693 L731 670 Q666 656 632 579 L373 -14 L348 -14 L77 595 Q48 657 0 669Z")
cut("M", 938, "M29 692 L215 690 L492 144 L738 691 L913 694 L912 669 Q841 663 841 598 L860 112 Q862 31 934 21 L933 -2 L673 -1 L673 22 Q759 26 755 106 L738 573 L472 -8 L449 -8 L164 567 L145 131 Q141 33 231 22 L232 0 L10 -2 L10 21 Q87 28 94 123 L117 591 Q119 662 29 669Z")
cut("J", 384, place(81, 0, PIER), "M269 293 L269 77 Q268 -165 5 -210 L-2 -188 Q167 -143 168 92 L168 293Z")
cut("K", 707, PIER, "M155 319 L446 603 Q505 664 423 670 L421 693 L667 693 L667 670 Q589 665 521 600 L288 383 L602 83 Q665 26 721 20 L722 -2 L541 -1 L217 328 L174 280 Z")
cut("X", 703, "M8 692 L276 692 L276 669 Q204 665 242 609 L596 94 Q637 31 709 22 L709 -1 L433 -1 L433 22 Q510 28 469 88 L108 607 Q70 663 9 670Z",
    "M436 693 L678 692 L678 670 Q611 664 549 589 L171 105 Q115 30 211 22 L211 0 L-4 -2 L-4 20 Q42 24 96 90 L496 609 Q538 665 436 669Z")
cut("Y", 703, "M-5 693 L258 693 L258 670 Q167 664 220 581 L375 327 L537 591 Q582 664 488 669 L488 693 L703 693 L703 671 Q651 664 595 586 L412 289 L412 94 Q412 25 499 21 L499 0 L222 -1 L222 21 Q309 26 309 89 L309 275 L94 601 Q52 668 -5 670Z")
cut("Z", 649, "M56 691 L617 692 L620 676 L155 44 L447 44 Q561 44 609 182 L634 175 L599 -1 L15 -1 L14 17 L477 651 L192 651 Q82 649 55 536 L30 541Z")

# Text size. Let the arches in a, d and e stay open when the game is at 720p.
cut("a", 458, "M52 335 C76 409 175 475 267 473 Q373 470 370 341 L360 104 Q357 15 435 76 L447 59 Q403 -8 347 -10 Q288 -12 276 59 Q195 -13 128 -13 C70 -13 24 28 26 95 C29 181 106 198 282 267 L283 320 C285 434 175 461 125 381 Q111 350 109 319 C103 286 42 296 52 335 Z",
    "-M282 232 C186 199 114 178 112 118 C111 39 198 24 274 91 Z")
cut("b", 536, TALL, BOWL)
cut("c", 443, "M410 403 Q420 381 393 352 Q371 331 350 353 C309 411 285 432 230 432 C156 431 107 351 113 247 C118 129 187 55 272 54 Q356 53 413 128 L431 111 Q354 -13 238 -12 C112 -11 22 83 22 218 C22 353 132 473 278 473 Q385 473 410 403Z")
cut("d", 555, ROUND, "M295 671 Q391 691 466 735 L473 727 L466 125 Q463 60 535 74 L535 51 Q445 23 392 -12 L379 -6 L384 603 Q386 655 295 651Z")
cut("e", 453, "M112 294 C110 155 175 55 276 55 Q358 55 417 132 L435 116 Q368 -12 238 -12 C106 -12 21 86 21 217 C21 363 120 472 252 473 C346 475 424 414 423 304 L413 299Z",
    "-M115 326 L330 335 C327 476 151 485 115 326Z")
cut("f", 331, "M13 442 L86 465 Q84 728 295 734 Q388 735 390 674 Q390 642 355 628 C327 616 305 696 253 694 C177 691 166 607 171 460 L307 460 L301 415 L171 414 L170 87 Q171 26 250 21 L250 -2 L14 -1 L15 21 Q85 24 85 84 L85 415 L13 414Z")
cut("g", 494, "M468 447 L467 405 L383 407 C469 295 370 147 218 148 Q186 148 163 154 Q74 97 194 84 L331 79 C523 72 496 -100 376 -180 C267 -253 24 -254 18 -128 Q16 -67 130 9 Q50 30 54 96 Q114 134 133 164 C-19 239 36 478 236 474 Q289 476 347 449Z",
    "-M222 443 C109 443 106 178 246 178 C359 178 352 443 222 443Z",
    "-M164 4 C39 -84 118 -186 251 -181 C377 -176 444 -44 336 -14 Q298 -4 164 4Z")
cut("h", 552, TALL, SHOULDER)
cut("i", 253, LOW, place(122, 647, POINT))
cut("j", 264, "M25 421 Q98 434 166 475 L175 469 L174 100 L89 100 L89 360 Q90 393 25 403Z", place(131, 647, POINT),
    "M89 219 L174 219 L174 38 C174 -133 67 -232 -41 -226 C-119 -221 -75 -109 -15 -163 C54 -220 89 -146 89 -6Z")
cut("k", 520, TALL, "M136 188 L338 379 Q386 433 308 440 L308 461 L490 461 L490 440 Q428 435 369 376 L263 275 L442 66 Q475 30 528 20 L529 -2 L395 0 L194 239 L146 182Z")
cut("l", 254, TALL)
cut("m", 838, LOW, place(6, 0, SHOULDER, .97), place(315, 0, SHOULDER, .946))
cut("n", 551, LOW, SHOULDER)
cut("o", 516, O, EYE)
cut("p", 537, "M16 411 Q94 438 155 480 L163 475 L165 -105 Q165 -186 243 -189 L243 -211 L15 -212 L16 -191 Q78 -181 78 -117 L78 341 Q78 388 16 392Z", BOWL)
cut("q", 538, ROUND, "M375 443 L460 477 L470 470 L462 -118 Q460 -184 523 -190 L523 -212 L298 -212 L299 -190 Q375 -185 375 -123Z")
cut("r", 378, LOW, "M138 319 C185 394 246 471 311 473 C392 478 381 340 309 372 C254 409 222 388 149 275 Z")
cut("s", 381, "M313 440 L325 331 L300 327 Q266 446 176 442 C101 440 81 353 147 314 L270 244 C417 165 344 -12 184 -13 Q96 -14 44 23 L31 151 L57 157 Q96 12 197 18 C284 22 306 106 229 154 L108 225 C-14 300 28 473 193 473 Q267 472 313 440Z")
cut("t", 309, "M17 429 Q106 486 148 560 L166 554 L164 461 L290 461 L286 416 L163 416 L163 139 C163 43 223 31 297 91 L311 72 C221 -47 75 -51 76 93 L78 416 L18 416 Z")
cut("u", 544, "M14 433 Q104 441 168 468 L176 461 L171 170 C169 41 264 15 375 123 L375 346 Q377 414 303 410 L303 432 Q390 444 454 470 L463 462 L459 128 Q456 65 526 78 L526 52 Q442 28 386 -12 L375 -4 L375 85 C223 -68 82 -34 83 148 L84 352 Q85 411 15 412Z")
cut("v", 480, "M-6 460 L207 460 L207 441 Q136 435 161 374 L264 122 L364 369 Q388 430 318 441 L318 460 L477 460 L478 441 Q441 434 409 369 L240 -13 L218 -13 L56 371 Q30 432 -6 440Z")
cut("w", 744, place(0, 0, REGULAR["W"][1][0], .72, .664))
cut("x", 481, place(8, 0, REGULAR["X"][1][0], .663, .664), place(8, 0, REGULAR["X"][1][1], .663, .664))
cut("y", 478, "M-5 461 L206 461 L207 439 Q140 428 162 372 L268 126 L359 370 Q380 425 316 440 L316 461 L475 461 L476 440 Q438 437 405 367 L187 -144 Q148 -232 53 -225 Q14 -213 20 -172 Q30 -129 74 -140 Q147 -166 178 -84 L224 11 L55 387 Q36 431 -5 439Z")
cut("z", 425, "M45 459 L393 459 L396 439 L127 36 L269 35 Q356 35 383 139 L405 135 L386 -1 L21 -1 L20 20 L291 424 L165 424 Q80 426 51 337 L28 342Z")

# The italic is recut with a single-storey a, curved feet, compact joins and
# asymmetric entry strokes. Inclination is in the matrices, never browser synthesis.
ENTRY = "M1 375 Q89 480 152 470 Q176 457 163 369 L157 0 L75 -5 L84 364 Q86 440 13 354Z"
FOOT = "M45 679 Q121 700 183 734 L192 728 L160 96 Q155 10 245 110 L260 94 C156 -51 65 -41 73 78 L100 620 Q102 662 45 660Z"
EXIT = "M140 323 C218 426 294 474 350 469 Q454 466 436 301 L412 89 Q402 16 489 114 L506 98 C428 -23 314 -64 324 85 L350 301 C370 464 281 445 143 272Z"
lean("a", 509, ROUND, "M369 434 L449 476 L459 473 L422 92 Q412 12 496 114 L509 97 C437 -33 329 -53 336 59Z")
lean("i", 262, "M5 371 C105 506 194 505 178 380 L151 86 Q139 17 234 112 L247 95 C156 -35 48 -53 66 84 L92 369 Q98 427 18 356Z", place(148, 637, POINT))
lean("l", 267, FOOT)
lean("h", 518, "M25 665 L190 738 L198 731 L151 1 L65 -5 L102 611 Q104 654 23 647Z", EXIT)
lean("n", 514, ENTRY, EXIT)
lean("m", 790, ENTRY, place(7, 0, SHOULDER, .90), place(279, 0, EXIT))
lean("r", 369, ENTRY, "M135 274 C184 395 262 496 331 469 C388 453 352 344 302 369 Q241 406 143 197Z")
lean("t", 319, "M2 421 Q80 461 154 563 L179 558 L168 461 L295 461 L289 422 L165 421 L141 116 Q128 -9 286 123 L298 102 C196 -46 38 -56 55 117 L81 420Z")
lean("e", 423, "M111 202 Q110 43 230 49 Q320 53 395 141 L413 126 C232 -133 -8 9 30 223 C53 357 176 477 303 472 C464 466 465 263 111 202Z", "-M115 234 C337 270 386 436 286 439 Q170 439 115 234Z")

# Chapter figures and printer's marks.
cut("0", 540, place(0, 0, OUT, .68, .964), place(0, 0, IN, .68, .964))
cut("1", 396, "M39 570 L237 689 L253 683 L249 109 Q247 31 357 25 L357 -1 L52 -1 L53 24 Q157 31 157 116 L157 535 Q158 584 53 544Z")
cut("2", 506, "M43 518 C100 743 469 752 465 517 C464 371 250 199 126 87 L335 87 Q429 85 461 175 L485 164 L445 0 L26 0 L26 28 C187 187 366 374 361 505 C358 658 150 665 67 506Z")
cut("3", 498, "M48 529 C136 754 441 720 424 538 Q415 450 284 385 C517 375 569 73 207 -15 Q68 -49 26 22 C7 62 51 106 92 74 C267 -97 468 252 279 319 Q242 334 149 321 L146 344 C513 505 228 724 69 512Z")
cut("4", 550, "M354 683 L400 683 L396 235 L508 235 L501 172 L398 172 L398 101 Q395 25 477 22 L476 0 L211 0 L211 23 Q308 31 308 89 L308 173 L9 174 L8 212Z", "-M77 236 L308 235 L312 552Z")
cut("5", 489, "M116 666 L439 666 L410 580 L155 580 L120 425 C563 458 569 59 204 -15 Q77 -39 29 16 C-3 79 63 101 97 68 C270 -91 468 222 275 303 Q205 334 64 317Z")
cut("6", 536, "M444 682 C225 617 131 475 129 318 C277 471 511 397 505 197 C498 -74 32 -124 30 248 C29 498 224 657 436 708Z", "-M130 270 C112 -40 406 -58 408 184 C407 357 261 403 130 270Z")
cut("7", 500, "M51 672 L468 672 L467 646 L196 -24 L119 -10 L399 580 L143 580 Q59 578 30 492 L9 501Z")
cut("8", 529, "M352 379 C591 234 510 -14 263 -14 C41 -14 -57 172 157 317 C-30 462 45 683 275 683 C482 683 531 498 352 379Z",
    "-M322 397 C477 543 325 710 190 630 Q40 537 322 397Z", "-M187 296 C40 122 201 -45 351 43 Q511 138 187 296Z")
cut("9", 536, place(535, 667, REGULAR["6"][1][0], -1, -1), place(535, 667, REGULAR["6"][1][1], -1, -1))
cut(" ", 231)
cut(".", 235, place(117, 44, POINT))
cut(",", 235, "M66 47 Q103 138 166 62 Q218 -46 52 -130 L41 -110 Q136 -31 97 9Z")
cut("·", 274, place(137, 252, POINT, .91, .91))
cut(":", 245, place(122, 51, POINT), place(122, 407, POINT))
cut("/", 396, "M12 -104 L342 706 L386 702 L56 -109Z")
cut("'", 176, "M31 697 L142 696 L96 470 L65 470Z")
cut("’", 190, place(-6, 610, REGULAR[","][1][0]))
cut("?", 414, "M33 559 C45 731 408 743 388 531 C377 422 218 419 207 211 L171 210 C148 355 289 442 289 546 C291 659 167 696 135 597 Q91 460 33 559Z", place(189, 45, POINT))
cut("◆", 600, "M299 633 Q380 445 567 355 Q381 273 300 72 Q222 266 33 354 Q217 439 299 633Z")
cut("§", 506, "M390 544 C361 751 26 649 195 532 L393 393 Q550 274 339 136 C541 -52 196 -224 76 -39 L58 78 L84 84 C153 -128 443 -25 288 99 L88 242 Q-73 351 138 488 C-42 662 283 840 398 681 L418 548Z", "-M171 462 Q38 365 171 266 L304 157 Q425 253 307 360 Z")

# Seven units on a hundred-unit pier. The channel follows the shoulder's
# curvature, narrows to nothing at the springing and never cuts a hairline.
PIER_CUT = 'M139 61 Q133 357 141 642'
CHANNELS = {
    'O': 'M261 637 C-3 487 59 126 295 55 M529 644 C779 524 741 195 541 70',
    'C': 'M282 651 C1 504 54 120 296 51',
    'H': PIER_CUT + ' M664 56 L666 648',
    'R': PIER_CUT + ' M396 658 Q640 580 461 407 M367 331 Q487 128 601 33',
    'E': PIER_CUT,
    'B': PIER_CUT + ' M376 658 Q613 586 436 418 M433 343 C589 292 621 113 445 52',
    'U': 'M136 644 L134 275 Q128 94 260 40',
    'N': 'M102 667 L626 51',
    'D': PIER_CUT + ' M466 639 C725 552 791 181 489 76',
}
EPOCH = 3850070400  # Fixed OpenType epoch seconds for reproducible sfnt checksums.


def name(c):
    return UV2AGL.get(ord(c), f"uni{ord(c):04X}")


def glyph(shapes, italic):
    """Compose non-zero contours. Wind counters against the exterior."""
    tt = TTGlyphPen(None)
    skew = (.97, 0, .178, 1, 2, 0) if italic else (1, 0, 0, 1, 0, 0)
    pen = Cu2QuPen(TransformPen(tt, skew), max_err=.65)
    for component in shapes:
        if isinstance(component, str):
            component = place(0, 0, component)
        path, matrix = component
        record = RecordingPen()
        parse_path(path.lstrip("-"), TransformPen(record, matrix))
        area = AreaPen(None)
        record.replay(area)
        assert area.value != 0
        reverse = (area.value < 0) == path.startswith("-")
        record.replay(ReverseContourPen(pen) if reverse else pen)
    result = tt.glyph()
    if shapes:
        result.flags[0] |= 0x40  # OVERLAP_SIMPLE for joined serifs and arches.
    return result


def build(italic=False):
    style = "Italic" if italic else "Regular"
    stem = "OchreboundDisplay" + ("-Italic" if italic else "")
    cuts = {**REGULAR, **ITALIC} if italic else REGULAR
    if italic:
        phrases = ("In production Golden afternoon Early morning Amber dusk Silver overcast "
                   "Night of the Basin Local time To the world, for the world. Opening the Old Quarter")
        cuts = {ch: cuts[ch] for ch in sorted(set(phrases))}
    fb = FontBuilder(1000, isTTF=True)
    fb.font.recalcTimestamp = False
    fb.font["head"].created = fb.font["head"].modified = EPOCH
    fb.font["head"].macStyle = 2 if italic else 0
    cmap = {ord(ch): name(ch) for ch in cuts}
    order = ['.notdef'] + list(cmap.values())
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    parts = {".notdef": (530, ["M45 0 L45 695 L484 695 L484 0Z", "-M96 53 L96 644 L433 644 L433 53Z"])}
    parts.update({name(c): spec for c, spec in cuts.items()})
    outlines = {key: glyph(shapes, italic) for key, (_, shapes) in parts.items()}
    fb.setupGlyf(outlines)
    metrics = {key: (round(advance * (.97 if italic else 1)), getattr(outlines[key], "xMin", 0))
               for key, (advance, _) in parts.items()}
    fb.setupHorizontalMetrics(metrics)
    fb.setupHorizontalHeader(ascent=793, descent=-249, lineGap=0)
    fb.setupNameTable({
        "familyName": "Ochrebound Display", "styleName": style,
        "uniqueFontIdentifier": "Ochrebound Display 1.000 " + style,
        "fullName": "Ochrebound Display " + style, "psName": "OchreboundDisplay-" + style,
        "version": "Version 1.000", "designer": "Ochrebound",
        "description": "Original Presshouse lettering for the Old Quarter.",
        "licenseDescription": (ROOT / "LICENSE").read_text(encoding="utf-8"), "licenseInfoURL": "https://opensource.org/license/mit",
    })
    fb.setupOS2(version=4, sTypoAscender=793, sTypoDescender=-249, sTypoLineGap=0,
                usWinAscent=815, usWinDescent=260, fsType=0, sxHeight=460, sCapHeight=691,
                usWeightClass=400, fsSelection=128 | (1 if italic else 64))
    fb.setupPost(italicAngle=-10 if italic else 0)
    fb.setupMaxp()
    positions = [f"pos {name(x)} {name(y)} {k};" for (x, y), k in KERN.items() if x in cuts and y in cuts]
    addOpenTypeFeaturesFromString(fb.font, "languagesystem DFLT dflt;\nlanguagesystem latn dflt;\n"
                                  "feature kern {\n" + "\n".join(positions) + "\n} kern;")
    ttf = UNITY / (stem + ".ttf")
    fb.save(ttf)
    woff = WEB / "fonts" / (stem + ".woff2")
    fb.font.flavor = "woff2"
    fb.save(woff)
    assert TTFont(woff).getBestCmap() == TTFont(ttf).getBestCmap()
    print(stem, len(cuts), "characters,", ttf.stat().st_size, "sfnt,", woff.stat().st_size, "WOFF2 bytes")
    return TTFont(ttf)


def wordmark(font):
    ink, channels = [], []
    letters = font.getGlyphSet()
    x = -29
    prev = ""
    for c in "OCHREBOUND":
        x += KERN.get(prev + c, 0)
        pen = SVGPathPen(letters)
        letters[c].draw(TransformPen(pen, (1, 0, 0, 1, x, 0)))
        ink.append(pen.getCommands())
        channels.append(f'<path transform="translate({x} 0)" d="{CHANNELS[c]}"/>')
        x += letters[c].width + 120
        prev = c
    width = x - 120 - 28
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="-3 0 {width+6} 740" '
           'fill="currentColor" aria-hidden="true" focusable="false">\n'
           '  <g transform="translate(0 714) scale(1 -1)">\n'
           f'    <path d="{"".join(ink)}"/>\n'
           '    <g id="inline" fill="none" stroke="var(--cut,#f3e9dc)" stroke-width="7" stroke-linecap="round">\n'
           '      ' + '\n      '.join(channels) + '\n'
           '    </g>\n  </g>\n</svg>\n')
    (WEB / "wordmark.svg").write_text(svg, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    (WEB / "fonts").mkdir(exist_ok=True)
    wordmark(build())
    build(italic=True)
