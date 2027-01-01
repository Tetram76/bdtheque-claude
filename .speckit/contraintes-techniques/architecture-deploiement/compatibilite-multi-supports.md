---
type: Contrainte technique
title: 'Compatibilité multi-supports'
description: 'Application responsive, mobile-first : PC, tablette, smartphone, dès 320 px de large ; s''applique à tout écran.'
applies_to:
  - 'src/Bdtheque.Frontend/**'
generated: { by: claude-code/claude-opus-5-6, at: 2027-01-01T16:10:51Z }
---

# Compatibilité multi-supports

- L'application doit être **responsive** : utilisable sur PC, tablette et smartphone.
- Le rendu et la navigation doivent s'adapter à toutes les tailles d'écran (approche *mobile-first*).
- **Plus petite largeur prise en charge : 320 px** (pixels CSS), d'après les WCAG (critère 1.4.10, *Reflow*), que l'application suit : c'est aussi la largeur que donnent un petit smartphone à l'affichage agrandi ou un écran de 1280 px zoomé à 400 %. Dès cette largeur, une page ne défile pas de côté et aucun contenu n'en recouvre un autre (décision de l'utilisateur, #930).
