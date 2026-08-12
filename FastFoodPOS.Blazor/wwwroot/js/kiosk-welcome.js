window.kioskWelcome = (function () {
    let handler = null;
    let el = null;

    function bindAttract(dotNetRef) {
        unbindAttract();
        el = document.getElementById("welcome-attract-hit");
        if (!el || !dotNetRef) return;

        handler = function (e) {
            // Ignore non-primary mouse buttons
            if (e.pointerType === "mouse" && typeof e.button === "number" && e.button !== 0)
                return;

            e.preventDefault();
            e.stopPropagation();
            dotNetRef.invokeMethodAsync("DismissAttractFromJs");
        };

        // pointerdown fires reliably on touch screens where click can be suppressed
        el.addEventListener("pointerdown", handler, { passive: false });
        el.addEventListener("click", handler, { passive: false });
    }

    function unbindAttract() {
        if (el && handler) {
            el.removeEventListener("pointerdown", handler);
            el.removeEventListener("click", handler);
        }
        el = null;
        handler = null;
    }

    return { bindAttract, unbindAttract };
})();
