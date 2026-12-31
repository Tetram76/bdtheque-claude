// « Le fanzine en risographie » (visuel/dashboard/le-fanzine-en-risographie.md): each piece of tape that holds a cover is laid
// by hand, a little off its place, a little longer or shorter, a little askew, its two ends cut roughly. Drawn at random at
// each display of a page, then kept as long as it is displayed.
// What is drawn is set by a sheet of the script itself, as the custom properties the stylesheets of the tapes read
// (--tape-…, themes/base.css), never on the elements, whose attributes an enhanced navigation of Blazor sets again.
// Loaded with every page whatever its theme, it draws nothing on a page of another: the random numbers of a page are those of its theme.
(() => {
    // The elements that carry a piece of tape, each with its own; the latest arrivals and the cards of a pile by their place.
    const HOLDERS = [
        ".dashboard-spotlight .cover-slot",
        ...[1, 2, 3, 4, 5, 6].map((place) => `.dashboard-latest li:nth-child(6n + ${place}) .cover-slot`),
        ".record-visual",
        ...[1, 2, 3].map((place) => `.record-visual .cover-pile .cover-slot:nth-child(${place})`),
        ".empty-collection-paste-here",
        ".empty-collection-paste-cover",
    ];
    // Slight on purpose: a piece of tape stays around the middle of the edge, and across it.
    const SHIFT = 0.375;
    const LIFT = 0.125;
    const LENGTH = 0.15;
    const TURN = 6;
    // How deep the scissors, or the teeth of a dispenser, bite into an end, and in how many strokes.
    const BITE = 0.25;
    const STROKES = 5;

    const around = (reach) => (Math.random() * 2 - 1) * reach;

    // The points of an end, from its top to its bottom, each as far into the tape as it was cut.
    const cut = () => Array.from({ length: STROKES + 1 }, (_, i) => ({ depth: (Math.random() * BITE).toFixed(3), at: (i / STROKES) * 100 }));

    function outline() {
        const right = cut().map(({ depth, at }) => `calc(100% - ${depth}rem) ${at}%`);
        const left = cut().map(({ depth, at }) => `${depth}rem ${at}%`).reverse();
        return `polygon(${[...right, ...left].join(", ")})`;
    }

    const lay = (holder) => `[data-theme="fanzine"] ${holder} {
        --tape-shift: ${around(SHIFT).toFixed(3)}rem;
        --tape-lift: ${around(LIFT).toFixed(3)}rem;
        --tape-length: ${(1 + around(LENGTH)).toFixed(3)};
        --tape-turn: ${around(TURN).toFixed(2)}deg;
        --tape-cut: ${outline()};
    }`;

    const sheet = new CSSStyleSheet();
    document.adoptedStyleSheets.push(sheet);

    // The page the tapes were laid on: the same one at another address of its own (the viewer of the visuals of a record,
    // opened above it) keeps them.
    let shownPath;

    function display() {
        if (document.documentElement.dataset.theme !== "fanzine" || location.pathname === shownPath)
            return;
        shownPath = location.pathname;
        sheet.replaceSync(HOLDERS.map(lay).join("\n"));
    }

    display();
    document.addEventListener("DOMContentLoaded", () => window.Blazor?.addEventListener("enhancedload", display));
})();
