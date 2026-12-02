
// =========================================================
// WEBSITE INITIALISATION
// =========================================================

document.addEventListener("DOMContentLoaded", () => {
    initialiseMobileMenu();
    initialiseScrollAnimations();
});


// =========================================================
// RESPONSIVE NAVIGATION
// =========================================================

function initialiseMobileMenu() {

    const header = document.querySelector(".site-header");
    const menuToggle = document.querySelector(".menu-toggle");
    const menu = document.querySelector(".menu");

    if (!header || !menuToggle || !menu) {
        return;
    }

    const menuIcon = menuToggle.querySelector("i");

    function setMenuState(isOpen) {

        menu.classList.toggle("open", isOpen);

        menuToggle.setAttribute(
            "aria-expanded",
            String(isOpen)
        );

        menuToggle.setAttribute(
            "aria-label",
            isOpen
                ? "Close navigation menu"
                : "Open navigation menu"
        );

        if (menuIcon) {
            menuIcon.classList.toggle("fa-bars", !isOpen);
            menuIcon.classList.toggle("fa-xmark", isOpen);
        }
    }

    menuToggle.addEventListener("click", () => {

        const isOpen = menu.classList.contains("open");

        setMenuState(!isOpen);
    });

    // Close when a navigation link is selected.

    menu.querySelectorAll("a").forEach(link => {

        link.addEventListener("click", () => {
            setMenuState(false);
        });
    });

    // Close when clicking outside the navigation.

    document.addEventListener("click", event => {

        if (!header.contains(event.target)) {
            setMenuState(false);
        }
    });

    // Keyboard accessibility.

    document.addEventListener("keydown", event => {

        if (event.key === "Escape" &&
            menu.classList.contains("open")) {

            setMenuState(false);
            menuToggle.focus();
        }
    });

    // Reset when switching to desktop layout.

    const desktopMedia = window.matchMedia(
        "(min-width: 1201px)"
    );

    desktopMedia.addEventListener("change", event => {

        if (event.matches) {
            setMenuState(false);
        }
    });
}


// =========================================================
// GLOBAL SCROLL REVEAL ANIMATIONS
// =========================================================

function initialiseScrollAnimations() {

    const elements = document.querySelectorAll(".reveal");

    if (elements.length === 0) {
        return;
    }

    function revealElement(element) {

        element.classList.add(
            "revealed",
            "reveal-visible"
        );
    }

    const prefersReducedMotion = window.matchMedia(
        "(prefers-reduced-motion: reduce)"
    ).matches;

    if (prefersReducedMotion ||
        !("IntersectionObserver" in window)) {

        elements.forEach(revealElement);

        return;
    }

    const observer = new IntersectionObserver(
        (entries, currentObserver) => {

            entries.forEach(entry => {

                if (!entry.isIntersecting) {
                    return;
                }

                revealElement(entry.target);

                currentObserver.unobserve(entry.target);
            });
        },
        {
            threshold: 0.12
        }
    );

    elements.forEach(element => {
        observer.observe(element);
    });
}
