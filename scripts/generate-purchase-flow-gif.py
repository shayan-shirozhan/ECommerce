#!/usr/bin/env python3
"""Generate the illustrative purchase-flow animation used by the README.

Requirements:
    python -m pip install Pillow

Run from the repository root:
    python scripts/generate-purchase-flow-gif.py
"""

from __future__ import annotations

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "docs" / "images" / "purchase-flow.gif"
WIDTH, HEIGHT = 1600, 900
BACKGROUND = "#F4F7FB"
INK = "#142238"
MUTED = "#607089"
BORDER = "#DCE4EF"
WHITE = "#FFFFFF"
ACCENT = "#176B87"
ACCENT_LIGHT = "#E5F3F7"
SUCCESS = "#1A7F5A"
SUCCESS_LIGHT = "#E7F5EE"

STEPS = [
    {
        "title": "Authenticate the customer",
        "detail": "Customer signs in and receives an access token",
        "endpoint": "POST  /api/auth/login",
    },
    {
        "title": "Build a multi-seller cart",
        "detail": "Add active offers from Seller 1 and Seller 2",
        "endpoint": "POST  /api/cart/items",
    },
    {
        "title": "Create one marketplace order",
        "detail": "One Order + seller-specific OrderGroups; stock is reserved",
        "endpoint": "POST  /api/orders/from-cart",
    },
    {
        "title": "Initiate payment",
        "detail": "Create a pending payment for the new order",
        "endpoint": "POST  /api/payments/orders/{orderId}/initiate-mock",
    },
    {
        "title": "Complete the mock payment",
        "detail": "Development gateway returns a simulated result",
        "endpoint": "POST  /api/payments/{paymentId}/complete-mock",
    },
    {
        "title": "Inspect the resulting order",
        "detail": "Customer sees payment status and seller-specific fulfillment",
        "endpoint": "GET   /api/orders/my/{orderId}",
    },
]


def load_font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = (
        [
            Path("C:/Windows/Fonts/arialbd.ttf"),
            Path("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"),
            Path("/usr/share/fonts/truetype/liberation2/LiberationSans-Bold.ttf"),
        ]
        if bold
        else [
            Path("C:/Windows/Fonts/arial.ttf"),
            Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"),
            Path("/usr/share/fonts/truetype/liberation2/LiberationSans-Regular.ttf"),
        ]
    )
    for candidate in candidates:
        if candidate.exists():
            return ImageFont.truetype(str(candidate), size=size)
    return ImageFont.load_default()


FONT_TITLE = load_font(43, bold=True)
FONT_SUBTITLE = load_font(23)
FONT_STEP = load_font(27, bold=True)
FONT_DETAIL = load_font(20)
FONT_ENDPOINT = load_font(18)
FONT_BADGE = load_font(17, bold=True)
FONT_NUMBER = load_font(23, bold=True)


def rounded(draw: ImageDraw.ImageDraw, box: tuple[int, int, int, int], radius: int, fill: str, outline: str | None = None, width: int = 1) -> None:
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def render_frame(active_index: int) -> Image.Image:
    image = Image.new("RGB", (WIDTH, HEIGHT), BACKGROUND)
    draw = ImageDraw.Draw(image)

    draw.text((92, 58), "THE MARKETPLACE PURCHASE FLOW", font=FONT_TITLE, fill=INK)
    draw.text(
        (96, 120),
        "A single customer checkout can contain offers from multiple sellers",
        font=FONT_SUBTITLE,
        fill=MUTED,
    )

    # A small context tag makes it explicit that this describes the API workflow,
    # rather than pretending to be a screenshot of a frontend.
    rounded(draw, (1220, 68, 1504, 116), 22, ACCENT_LIGHT)
    draw.text((1250, 81), "ILLUSTRATIVE API FLOW", font=FONT_BADGE, fill=ACCENT)

    card_left, card_right = 96, 1504
    card_top = 184
    card_height = 80
    row_gap = 14
    number_x = 151
    text_x = 222
    endpoint_right = 1457
    endpoint_width = 525

    for index, step in enumerate(STEPS):
        top = card_top + index * (card_height + row_gap)
        bottom = top + card_height
        is_active = index == active_index
        is_complete = index < active_index

        if is_active:
            fill, outline = WHITE, ACCENT
            outline_width = 4
        elif is_complete:
            fill, outline = SUCCESS_LIGHT, "#C7E8D8"
            outline_width = 1
        else:
            fill, outline = WHITE, BORDER
            outline_width = 1

        rounded(draw, (card_left, top, card_right, bottom), 20, fill, outline, outline_width)

        circle_fill = SUCCESS if is_complete else (ACCENT if is_active else "#E8EDF4")
        circle_text = WHITE if (is_complete or is_active) else MUTED
        draw.ellipse((number_x - 23, top + 17, number_x + 23, top + 63), fill=circle_fill)
        draw.text((number_x, top + 40), str(index + 1), font=FONT_NUMBER, fill=circle_text, anchor="mm")

        title_color = INK if (is_active or is_complete) else "#42536B"
        detail_color = MUTED if (is_active or is_complete) else "#7C899B"
        draw.text((text_x, top + 8), step["title"], font=FONT_STEP, fill=title_color)
        draw.text((text_x, top + 43), step["detail"], font=FONT_DETAIL, fill=detail_color)

        pill_left = endpoint_right - endpoint_width
        rounded(draw, (pill_left, top + 32, endpoint_right, top + 70), 11, "#F0F4F8")
        draw.text((pill_left + 18, top + 42), step["endpoint"], font=FONT_ENDPOINT, fill="#3A4D65")

        if is_complete:
            badge_text, badge_fill, badge_color = "DONE", SUCCESS_LIGHT, SUCCESS
        elif is_active:
            badge_text, badge_fill, badge_color = "IN PROGRESS", ACCENT_LIGHT, ACCENT
        else:
            badge_text, badge_fill, badge_color = "NEXT", "#F0F3F7", MUTED

        badge_box = (card_right - 126, top + 4, card_right - 16, top + 26)
        rounded(draw, badge_box, 11, badge_fill)
        draw.text(((badge_box[0] + badge_box[2]) // 2, (badge_box[1] + badge_box[3]) // 2), badge_text, font=FONT_BADGE, fill=badge_color, anchor="mm")

        if index < len(STEPS) - 1:
            connector_x = number_x
            start_y = bottom + 2
            end_y = bottom + row_gap - 2
            connector_color = SUCCESS if index < active_index else BORDER
            draw.line((connector_x, start_y, connector_x, end_y), fill=connector_color, width=4)
            draw.polygon(
                [
                    (connector_x - 7, end_y - 8),
                    (connector_x + 7, end_y - 8),
                    (connector_x, end_y),
                ],
                fill=connector_color,
            )

    footer_y = 815
    draw.line((96, footer_y - 20, 1504, footer_y - 20), fill=BORDER, width=2)
    draw.text((98, footer_y), "ORDER", font=FONT_BADGE, fill=ACCENT)
    draw.text((185, footer_y - 1), "1 marketplace order", font=FONT_DETAIL, fill=INK)
    draw.text((690, footer_y), "FULFILLMENT", font=FONT_BADGE, fill=ACCENT)
    draw.text((835, footer_y - 1), "Independent seller order groups", font=FONT_DETAIL, fill=INK)

    return image


def main() -> None:
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    frames = [render_frame(index) for index in range(len(STEPS))]
    # Hold the final state slightly longer so the completed flow is readable.
    frames.extend([frames[-1].copy(), frames[-1].copy()])
    frames[0].save(
        OUTPUT,
        save_all=True,
        append_images=frames[1:],
        duration=[900] * (len(frames) - 1) + [1500],
        loop=0,
        optimize=True,
        disposal=2,
    )
    print(f"Generated {OUTPUT.relative_to(ROOT)} ({OUTPUT.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
