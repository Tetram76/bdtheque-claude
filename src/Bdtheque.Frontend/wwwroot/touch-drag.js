// Drags the items of a list with a finger, after a long press (the visuals of an edition, visuel/saisie-edition/contenu.md; #821):
// browsers disagree on dragging with a finger, when they offer it at all, while the mouse has the drag events of the browser. The
// script only turns the finger into those events (dragstart, drop, dragend), which the component already handles: what a drop does
// stays in C#. An item is a draggable element of the list, dropped on one of its own group only (data-group). The finger that
// moves before the long press scrolls the page as anywhere else.
const LongPress = 400;
// A finger is never quite still.
const Tolerance = 10;
// The part of the screen, at its top and its bottom, where the finger scrolls the page under the item it holds.
const ScrollEdge = 1 / 6;
const ScrollStep = 8;

customElements.define("app-touch-drag", class extends HTMLElement {
    constructor() {
        super();
        this.press = null;
        this.addEventListener("touchstart", event => this.start(event), { passive: true });
        // Listened to from the start: Safari does not let a listener added during the touch prevent the scrolling.
        this.addEventListener("touchmove", event => this.move(event), { passive: false });
        this.addEventListener("touchend", event => this.end(event));
        this.addEventListener("touchcancel", () => this.release());
        // The menu of the browser for a long press on an image.
        this.addEventListener("contextmenu", event => {
            if (this.press)
                event.preventDefault();
        });
    }

    disconnectedCallback() {
        this.release();
    }

    start(event) {
        const wasPressed = this.press !== null;
        this.release();
        const item = event.target.closest("[draggable]");
        // A second finger (a zoom), or a control of the item.
        if (wasPressed || event.touches.length > 1 || !item || event.target.closest("button, a, [popover]"))
            return;
        const { clientX: x, clientY: y } = event.touches[0];
        // Not dragged by the browser itself, which some start on a long press.
        item.draggable = false;
        this.press = { item, x, y, startX: x, startY: y, timer: setTimeout(() => this.lift(), LongPress) };
    }

    // The item lifted under the finger is a copy, in the top layer, after the list Blazor renders and alone in its place.
    lift() {
        const { item } = this.press;
        const bounds = item.getBoundingClientRect();
        const copy = item.cloneNode(true);
        copy.querySelectorAll("[popover]").forEach(menu => menu.remove());
        copy.dataset.lifted = "";
        copy.inert = true;
        copy.popover = "manual";
        copy.style.inlineSize = `${bounds.width}px`;
        copy.style.blockSize = `${bounds.height}px`;
        this.append(copy);
        copy.showPopover();
        Object.assign(this.press, { copy, left: bounds.left, top: bounds.top });
        this.raise(item, "dragstart");
        this.follow();
    }

    follow() {
        const press = this.press;
        if (!press?.copy)
            return;
        const edge = innerHeight * ScrollEdge;
        if (press.y < edge)
            scrollBy({ top: -ScrollStep, behavior: "instant" });
        else if (press.y > innerHeight - edge)
            scrollBy({ top: ScrollStep, behavior: "instant" });

        press.copy.style.left = `${press.left + press.x - press.startX}px`;
        press.copy.style.top = `${press.top + press.y - press.startY}px`;
        const under = document.elementFromPoint(press.x, press.y)?.closest("[data-group]");
        const target = under && under !== press.item && this.contains(under) && under.dataset.group === press.item.dataset.group ? under : null;
        if (target !== press.target) {
            delete press.target?.dataset.target;
            if (target)
                target.dataset.target = "";
            press.target = target;
        }
        press.frame = requestAnimationFrame(() => this.follow());
    }

    move(event) {
        const press = this.press;
        if (!press)
            return;
        press.x = event.touches[0].clientX;
        press.y = event.touches[0].clientY;
        if (press.copy)
            event.preventDefault();
        else if (Math.hypot(press.x - press.startX, press.y - press.startY) > Tolerance)
            this.release();
    }

    end(event) {
        if (this.press?.copy) {
            // No click where the finger is lifted.
            event.preventDefault();
            if (this.press.target)
                this.raise(this.press.target, "drop");
        }
        this.release();
    }

    release() {
        const press = this.press;
        if (!press)
            return;
        this.press = null;
        clearTimeout(press.timer);
        cancelAnimationFrame(press.frame);
        press.item.draggable = true;
        delete press.target?.dataset.target;
        if (press.copy) {
            press.copy.remove();
            this.raise(press.item, "dragend");
        }
    }

    raise(element, type) {
        element.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: new DataTransfer() }));
    }
});
