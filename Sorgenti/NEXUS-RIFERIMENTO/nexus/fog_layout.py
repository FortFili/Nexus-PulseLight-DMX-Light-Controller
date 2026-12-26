"""Bounded geometry for the fog page preview, in logical pixels."""


def preview_geometry(width, height):
    # The widget has a 180 x 118 minimum. Do not scale the machine with the page.
    badge_w, badge_h = 92, 28
    badge_x = width - badge_w - 16
    body_x = 18
    body_w = min(126, max(24, badge_x - body_x - 23))
    body_h = min(34, height - 24)
    body_y = (height - body_h) / 2 - 4
    nozzle_x = body_x + body_w - 2
    nozzle_y = body_y + body_h * .28
    nozzle_w, nozzle_h = 12, body_h * .44
    plume_w = max(0, min(76, badge_x - nozzle_x - nozzle_w - 10))
    return ((body_x, body_y, body_w, body_h),
            (nozzle_x, nozzle_y, nozzle_w, nozzle_h),
            (badge_x, 16, badge_w, badge_h), plume_w)
