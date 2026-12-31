"""Exercise live PNG previews in the disposable Bloodnity sandbox."""
import m2

def verify():
    m2.action("connect")
    m2.action("arm")
    start = m2.action("png")
    fields = {f["property"]: f for f in m2.call("targets")[0]["targets"]}

    def set_slot(prop, old, new, status="applied"):
        f = fields[prop]
        assert f["unit"] == "png-slot" and not f["canKeep"]
        return m2.call("set", status, target=f["target"], property=prop,
                       unit=f["unit"], mode="live", expected=old, value=new)[0].get("undo")

    def check(sprite, extra=None):
        state = m2.action("png-check")
        assert state["play"] == start["play"] and state["ticks"] > start["ticks"]
        assert state["sprite"] == sprite and state["children"] == int(extra is not None), state
        if extra:
            assert state["child"] == extra

    swap, add = "image.swap", "image.add"
    set_slot(add, 0, 1.5, "invalid_number")
    set_slot(swap, 0, 3, "out_of_range")
    first = set_slot(swap, 0, 1)
    second = set_slot(add, 0, 2)
    check("preview-1.png", "preview-2.png")
    third = set_slot(swap, 1, 2)
    m2.call("undo", "conflict", undo=first)
    m2.call("undo", "undone", undo=third)
    m2.call("undo", "undone", undo=second)
    check("preview-1.png")
    m2.call("undo", "undone", undo=first)
    check("original")
    set_slot(add, 0, 1)
    set_slot(swap, 0, 2)
    m2.action("disconnect")
    check("original")
    m2.action("connect")
    m2.action("arm")
    m2.action("png")
    fields = {f["property"]: f for f in m2.call("targets")[0]["targets"]}
    token = set_slot(swap, 0, 1)
    m2.action("png-external")
    m2.call("undo", "stale_target", undo=token)
    m2.action("disconnect")

if __name__ == "__main__":
    with m2.sandbox_trial("images"):
        verify()
    print("PASS live PNGs")
