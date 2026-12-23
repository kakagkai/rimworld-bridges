#!/usr/bin/env python3
"""Draws About/Preview.png of both mods. Needs rsvg-convert and the Anton font."""
import math
import random
import subprocess

W, H, R = 1280, 720, 44
DX, DY = R * math.sqrt(3), R * 1.5
ENEMY, OURS, INK, PAPER = '#d9482b', '#f2c14e', '#14181a', '#f4ead2'
LAND = {'sea': '#27475a', 'coast': '#2f5668', 'sand': '#a8935f', 'grass': '#6f7f4a', 'wood': '#4f6640', 'hill': '#7a6d50'}


def centre(c, r):
    return DX * (c + 0.5 * (r % 2)), DY * r


def hexagon(x, y, k=1.0):
    return ' '.join(f'{x + k * R * math.sin(math.pi / 3 * i):.1f},{y - k * R * math.cos(math.pi / 3 * i):.1f}' for i in range(6))


def shade(colour, f):
    return '#' + ''.join(f'{max(0, min(255, round(int(colour[i:i + 2], 16) * f))):02x}' for i in (1, 3, 5))


def terrain(seed, sea):
    rnd = random.Random(seed)
    waves = [(rnd.uniform(.003, .011), rnd.uniform(.003, .011), rnd.uniform(0, 6.3), rnd.uniform(.5, 1)) for _ in range(7)]
    out = []
    for r in range(-1, 13):
        for c in range(-1, 19):
            x, y = centre(c, r)
            h = sum(a * math.sin(fx * x + fy * y + p) for fx, fy, p, a in waves) / 3 + sea(x, y)
            kind = 'sea' if h < -.75 else 'coast' if h < -.5 else 'sand' if h < -.3 else 'grass' if h < .25 else 'wood' if h < .65 else 'hill'
            col = shade(LAND[kind], rnd.uniform(.93, 1.07))
            out.append(f'<polygon points="{hexagon(x, y, .97)}" fill="{col}"/>')
            if kind == 'wood':
                for dx, dy in ((-13, 6), (3, -6), (15, 10)):
                    out.append(f'<path d="M{x + dx - 8:.1f},{y + dy + 9:.1f} l8,-20 l8,20z" fill="{shade(col, .74)}"/>')
            elif kind == 'hill':
                out.append(f'<path d="M{x - 24:.1f},{y + 13:.1f} l15,-25 l8,12 l7,-9 l16,22z" fill="{shade(col, .74)}"/>')
    return ''.join(out)


def route(cells):
    pts = [centre(*c) for c in cells]
    d = 'M' + ' L'.join(f'{x:.1f},{y:.1f}' for x, y in pts)
    return (f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="15" stroke-linejoin="round" stroke-linecap="round" opacity=".55"/>'
            f'<path d="{d}" fill="none" stroke="{ENEMY}" stroke-width="7" stroke-linejoin="round" stroke-dasharray="17 11"/>')


def base(cell, colour, k=1.0):
    x, y = centre(*cell)
    houses = ''.join(f'<path d="M{dx - 9},{dy + 9} v-11 l9,-9 l9,9 v11z"/>' for dx, dy in ((-13, 3), (12, 5), (0, -8)))
    return (f'<g transform="translate({x:.1f},{y:.1f}) scale({k})"><circle r="37" fill="{INK}"/><circle r="32" fill="{colour}"/>'
            f'<g fill="{INK}">{houses}</g></g>')


def outpost(cell):
    x, y = centre(*cell)
    return (f'<g transform="translate({x:.1f},{y:.1f})"><path d="M0,-34 L30,0 L0,34 L-30,0z" fill="{INK}"/>'
            f'<path d="M0,-27 L23,0 L0,27 L-23,0z" fill="{OURS}"/><path d="M-9,12 v-16 h-3 v-8 h24 v8 h-3 v16z" fill="{INK}"/></g>')


def column(cell, k=1.0):
    """A pennant with three marchers under it."""
    x, y = centre(*cell)
    men = ''.join(f'<circle cx="{dx}" cy="6" r="7"/><path d="M{dx - 9},28 q0,-15 9,-15 q9,0 9,15z"/>' for dx in (-21, 0, 21))
    return (f'<g transform="translate({x:.1f},{y:.1f}) scale({k})" stroke="{INK}" stroke-width="9" stroke-linejoin="round" paint-order="stroke">'
            f'<g fill="{PAPER}">{men}</g><path d="M-3,-2 V-58 h5 L42,-43 L2,-28 V-2z" fill="{ENEMY}"/></g>')


def camp(cell):
    x, y = centre(*cell)
    tents = ''.join(f'<path d="M{dx - 20},{dy + 15} L{dx},{dy - 17} L{dx + 20},{dy + 15}z" fill="{ENEMY}"/>'
                    f'<path d="M{dx - 6},{dy + 15} L{dx},{dy - 1} L{dx + 6},{dy + 15}z" fill="{INK}" stroke="none"/>'
                    for dx, dy in ((-19, -9), (20, -6), (0, 13)))
    return f'<g transform="translate({x:.1f},{y:.1f})" stroke="{INK}" stroke-width="8" stroke-linejoin="round" paint-order="stroke">{tents}</g>'


def ring(cell):
    x, y = centre(*cell)
    return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="55" fill="none" stroke="{ENEMY}" stroke-width="6" stroke-dasharray="4 14" stroke-linecap="round"/>'


def draw(path, seed, sea, scene, lines, tag):
    y, text = H - 62 - sum(s * 1.08 for _, s, _ in lines[1:]), []
    for i, (s, size, colour) in enumerate(lines):
        y += size * 1.08 if i else 0
        text.append(f'<text x="56" y="{y - 40:.0f}" font-size="{size}" fill="{colour}">{s}</text>')
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}"><defs>'
           f'<linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset=".38" stop-color="{INK}" stop-opacity="0"/>'
           f'<stop offset=".72" stop-color="{INK}" stop-opacity=".9"/><stop offset="1" stop-color="{INK}"/></linearGradient></defs>'
           f'<rect width="{W}" height="{H}" fill="{INK}"/>{terrain(seed, sea)}{scene}<rect width="{W}" height="{H}" fill="url(#g)"/>'
           f'<g font-family="Anton" letter-spacing="1">{"".join(text)}'
           f'<text x="58" y="{H - 42}" font-size="34" fill="{PAPER}" opacity=".85" letter-spacing="1.5">{tag}</text></g></svg>')
    subprocess.run(['rsvg-convert', '-w', str(W), '-o', path], input=svg.encode(), check=True)


home = (3, 3)
draw('EmpireTaop/About/Preview.png', 5, lambda x, y: .35 - max(0, 260 - x) / 170,
     route([(14, 2), (13, 2), (12, 3), (11, 3), (10, 3), (9, 2), (8, 2), (7, 3), (6, 3), (5, 3)])
     + ring(home) + base(home, OURS, 1.12) + camp((5, 3)) + column((9, 2), 1.15) + base((14, 2), ENEMY, 1.12),
     [('EMPIRE REFACTORED +', 104, OURS), ('THESE ARE OUR PEOPLE', 128, PAPER)], 'ENEMIES MARCH ON YOUR SETTLEMENTS')
draw('EmpireRimWar/About/Preview.png', 11, lambda x, y: .3 - max(0, x - 1050) / 160,
     route([(1, 1), (2, 1), (3, 2), (4, 2), (5, 2), (6, 3), (7, 3)]) + route([(14, 1), (13, 1), (12, 1), (11, 1), (10, 2), (9, 2), (8, 3)])
     + route([(14, 4), (13, 4), (12, 4)]) + ring((8, 3)) + base((8, 3), OURS, 1.12) + outpost((11, 4))
     + column((4, 2)) + column((11, 1)) + base((1, 1), ENEMY) + base((14, 1), ENEMY) + base((14, 4), ENEMY, .9),
     [('EMPIRE REFACTORED +', 104, OURS), ('RIM WAR', 170, PAPER)], 'WARBANDS MARCH ON YOUR SETTLEMENTS')
