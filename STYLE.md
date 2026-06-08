# ImgConv Style Guide

This document outlines the complete design system and CSS styling used in ImgConv. Follow this guide to reproduce or extend the retro terminal aesthetic.

## Design Philosophy

**Core Concept:** CRT Terminal Aesthetic
- Inspired by classic computer terminals and command-line interfaces
- Dark background with high-contrast amber and cyan accents
- Monospace typography for authentic terminal feel
- Subtle CRT effects (scanlines, screen flicker, glow)
- Sharp edges, no rounded corners
- Glowing text effects reminiscent of phosphor displays

**Visual Themes:**
- **Retro Computing** - Early terminal/CLI aesthetics
- **High Contrast** - Clear readability on dark backgrounds
- **Minimal Decoration** - Functional, utilitarian design
- **Interactive Feedback** - Clear hover and focus states

---

## Color Palette

### Primary Colors

```css
:root {
    /* Backgrounds */
    --bg: #0a0a0a;           /* Main background - Near black */
    --bg-2: #050505;         /* Secondary background - Darker variant */
    --surface: #1a1a1a;       /* Card backgrounds - Dark gray */
    --surface-strong: #222222;/* Elevated surfaces */
    
    /* Text */
    --text: #d4d4d4;          /* Primary text - Light gray */
    --text-bright: #ffffff;   /* Bright text - White */
    --muted: #666666;         /* Secondary text - Medium gray */
    
    /* Borders */
    --border: #333333;        /* Border color */
    
    /* Accents */
    --accent: #ffb000;        /* Primary accent - Amber */
    --accent-2: #00d4ff;      /* Secondary accent - Cyan */
    --accent-3: #00ff88;      /* Tertiary accent - Green */
    
    /* Errors */
    --error: #ff3344;         /* Error color - Bright red */
    --error-soft: #330011;    /* Error background - Dark red */
    
    /* Effects */
    --shadow: 4px 4px 0px rgba(0, 0, 0, 0.8);  /* Hard shadow */
    --glow: 0 0 10px rgba(255, 176, 0, 0.3);   /* Text glow */
}
```

### Color Usage Guidelines

| Color | Usage |
|-------|-------|
| `#ffb000` (Amber) | Primary actions, headings, important text, buttons |
| `#00d4ff` (Cyan) | Secondary actions, labels, eyebrow text |
| `#00ff88` (Green) | Success states, format badges, terminal cursor |
| `#ff3344` (Red) | Errors, warnings, destructive actions |
| `#d4d4d4` | Body text, descriptions |
| `#666666` | Hints, helper text, secondary info |
| `#0a0a0a` | Page background |
| `#1a1a1a` | Card surfaces |

### Contrast Ratios

- **Amber on black:** 10.5:1 (WCAG AAA)
- **Cyan on black:** 8.3:1 (WCAG AAA)
- **Green on black:** 11.8:1 (WCAG AAA)
- **Gray text on black:** 8.7:1 (WCAG AAA)

---

## Typography

### Font Stack

```css
font-family: "Courier New", Consolas, "Lucida Console", monospace;
```

**Fallback Order:**
1. Courier New (Primary - Windows/macOS)
2. Consolas (Windows)
3. Lucida Console (macOS)
4. Systemmonospace

### Font Sizes

| Element | Size | Line Height | Letter Spacing |
|---------|------|-------------|----------------|
| h1 (Title) | `clamp(1.3rem, 2.5vw, 1.8rem)` | 1.3 | 0.05em |
| h2 (Card Title) | 1rem | - | 0.05em |
| h3 (Section) | 0.85rem | - | 0.05em |
| Body | 0.95rem | 1.7 | normal |
| Small | 0.75rem | 1.5 | 0.1em - 0.2em |
| Eyebrow | 0.7rem | - | 0.3em |
| Button | 0.9rem | - | 0.15em |

### Text Transformations

- **Headings:** `text-transform: uppercase`
- **Labels:** `text-transform: uppercase`
- **Buttons:** `text-transform: uppercase`
- **Footer:** `text-transform: uppercase`

### Text Effects

#### Glow Effect
```css
text-shadow: 0 0 10px var(--accent);
text-shadow: 0 0 20px var(--accent);
text-shadow: 0 0 30px var(--accent);
```

#### Selection
```css
::selection {
    background: var(--accent);
    color: var(--bg);
}
```

---

## Spacing System

### Base Units
```css
/* All spacing uses rem for scalability */
--space-xs: 0.25rem;   /* 4px */
--space-sm: 0.5rem;    /* 8px */
--space-md: 1rem;      /* 16px */
--space-lg: 1.5rem;    /* 24px */
--space-xl: 2rem;      /* 32px */
--space-2xl: 2.5rem;   /* 40px */
```

### Component Padding

| Component | Padding |
|-----------|---------|
| `.hero-card` | 2rem |
| `.converter-card` | 1.5rem |
| `.support-card` | 1.5rem |
| `.field` | 0.75rem 1rem |
| `.submit-button` | 1rem 1.5rem |

### Gaps

| Container | Gap |
|-----------|-----|
| `.hero-grid` | 2.5rem |
| `.support-grid` | 2rem |
| `.converter-form` | 1.5rem |
| `.field` | 0.6rem |
| `.hero-points` | 1rem |
| `.format-badges` | 0.5rem |

---

## Visual Effects

### 1.Scanlines (CRT Effect)

**Overlay Pattern:**
```css
html::before {
    content: '';
    position: fixed;
    inset: 0;
    background: 
        repeating-linear-gradient(
            0deg,
            transparent,
            transparent 2px,
            rgba(0, 0, 0, 0.1) 2px,
            rgba(0, 0, 0, 0.1) 4px
        );
    pointer-events: none;
    z-index: 9999;
}
```

**Moving Scanline:**
```css
@keyframes scanline {
    0% { transform: translateY(-100%); }
    100% { transform: translateY(100vh); }
}

html::after {
    content: '';
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    height: 2px;
    background: rgba(255, 255, 255, 0.03);
    animation: scanline 8s linear infinite;
    pointer-events: none;
    z-index: 9998;
}
```

### 2. Screen Flicker

```css
@keyframes flicker {
    0%, 100% { opacity: 1; }
    92% { opacity: 1; }
    93% { opacity: 0.8; }
    94% { opacity: 1; }
    95% { opacity: 0.9; }
    96% { opacity: 1; }
}

body {
    animation: flicker 10s infinite;
}
```

### 3. Blinking Cursor

```css
@keyframes blink {
    0%, 50% { opacity: 1; }
    51%, 100% { opacity: 0; }
}

/* Usage */
.element::before {
    content: '>';
    animation: blink 1.2s step-end infinite;
}
```

### 4. Pulsing Animation

```css
@keyframes pulse {
    0%, 100% { opacity: 1; }
    50% { opacity: 0.5; }
}

/* Usage */
.brand-mark {
    animation: pulse 2s ease-in-out infinite;
}
```

### 5. Gradient Borders

```css
/* Top border gradient */
.card::before {
    content: '';
    position: absolute;
    top: 0;
    left: 0;
    right: 0;
    height: 1px;
    background: linear-gradient(90deg, transparent, var(--accent-2), transparent);
    opacity: 0.5;
}
```

### 6. Hard Shadows

```css
/* Retro hard shadow effect */
box-shadow: 4px 4px 0px rgba(0, 0, 0, 0.8);
```

### 7. Glowing Edges

```css
/* Vertical edge glow */
.site-shell::before {
    border-left: 1px solid rgba(255, 176, 0, 0.1);
    border-right: 1px solid rgba(255, 176, 0, 0.1);
}
```

---

## Components

### Cards

**Base Card:**
```css
.card {
    border: 1px solid var(--border);
    background: var(--surface);
    box-shadow: var(--shadow);
    position: relative;
}

/* Accent card (primary action) */
.card-primary {
    border: 2px solid var(--accent);
}
```

### Buttons

**Primary Button:**
```css
.button-primary {
    border: 2px solid var(--accent);
    padding: 1rem 1.5rem;
    background: transparent;
    color: var(--accent);
    font-weight: 800;
    letter-spacing: 0.15em;
    cursor: pointer;
    text-transform: uppercase;
    transition: all 0.15s ease;
    box-shadow: var(--shadow);
}

.button-primary:hover {
    background: var(--accent);
    color: var(--bg);
    box-shadow: 2px 2px 0px rgba(255, 176, 0, 0.5);
}

.button-primary:active {
    transform: translate(2px, 2px);
    box-shadow: none;
}
```

### Form Fields

**Input/Select:**
```css
.field-input {
    width: 100%;
    border: 1px solid var(--border);
    background: var(--bg);
    color: var(--text);
    padding: 0.75rem 1rem;
    cursor: pointer;
    transition: all 0.15s ease;
}

.field-input:hover {
    border-color: var(--accent);
}

.field-input:focus {
    outline: none;
    border-color: var(--accent);
    box-shadow: 0 0 0 1px var(--accent), inset 0 0 20px rgba(255, 176, 0, 0.05);
}
```

**Label:**
```css
.field-label {
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--accent-2);
    font-size: 0.75rem;
}

.field-label::before {
    content: '>';
    color: var(--accent-2);
    opacity: 0.5;
}
```

### Error Banner

```css
.error-banner {
    padding: 0.75rem 1rem;
    border: 1px solid var(--error);
    background: rgba(255, 51, 68, 0.1);
    color: var(--error);
    font-weight: 700;
    text-transform: uppercase;
    animation: pulse 1.5s ease-in-out infinite;
}

.error-banner::before {
    content: '!!';
    margin-right: 0.75rem;
    animation: blink 0.5s step-end infinite;
}
```

### Format Badges

```css
.badge {
    padding: 0.35rem 0.5rem;
    border: 1px solid var(--border);
    background: var(--bg);
    color: var(--accent-3);
    font-size: 0.7rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.05em;
    transition: all 0.15s ease;
}

.badge:hover {
    border-color: var(--accent-3);
    background: rgba(0, 255, 136, 0.1);
    text-shadow: 0 0 10px var(--accent-3);
}
```

---

## Layout Patterns

### Grid System

```css
/* Main 2-column layout */
.hero-grid {
    display: grid;
    grid-template-columns: minmax(0, 1.2fr) minmax(340px, 0.8fr);
    gap: 2.5rem;
    align-items: start;
}

/* 3-column feature grid */
.hero-points {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
}

/* 2-column support grid */
.support-grid {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 2rem;
}
```

### Responsive Breakpoints

```css
/* Tablet breakpoint */
@media (max-width: 900px) {
    .hero-grid,
    .support-grid,
    .hero-points {
        grid-template-columns: 1fr;
    }
}

/* Mobile breakpoint */
@media (max-width: 640px) {
    .site-header {
        flex-direction: column;
    }
    
    .hero-card,
    .converter-card {
        padding: 1.25rem;
    }
}
```

---

## Animation Timing

| Animation | Duration | Timing Function |
|-----------|----------|-----------------|
| Blink | 1.2s | step-end |
| Pulse | 2s | ease-in-out |
| Flicker | 10s | linear |
| Scanline | 8s | linear |
| Hover transitions | 0.15s | ease |
| Button active | instant | translate |

---

## CSS Variables Reference

### Complete Variable Set

```css
:root {
    /* Colors */
    --bg: #0a0a0a;
    --bg-2: #050505;
    --surface: #1a1a1a;
    --surface-strong: #222222;
    --text: #d4d4d4;
    --text-bright: #ffffff;
    --muted: #666666;
    --border: #333333;
    --accent: #ffb000;
    --accent-2: #00d4ff;
    --accent-3: #00ff88;
    --error: #ff3344;
    --error-soft: #330011;
    
    /* Effects */
    --shadow: 4px 4px 0px rgba(0, 0, 0, 0.8);
    --glow: 0 0 10px rgba(255, 176, 0, 0.3);
}
```

---

## Accessibility Considerations

1. **Contrast Ratios:** All text meets WCAG AA minimum (4.5:1)
2. **Focus States:** Visible focus outlines with matching accent color
3. **Animations:** Prefers-reduced-motion media query support
4. **Font Sizing:** Uses rem units for scalability
5. **Interactive Areas:** Minimum44px touch targets
6. **Color Independence:** Information not conveyed by color alone

---

## Implementation Checklist

To implement this style in a new project:

1. **Set up CSS variables** in `:root`
2. **Include CRT effects:**
   - Scanlines overlay
   - Moving scanline animation
   - Screen flicker animation
3. **Apply base styles:**
   - Monospace font stack
   - Dark background
   - Hard shadows
4. **Create component styles:**
   - Cards with gradient borders
   - Buttons with fill animations
   - Form fields with glow focus
5. **Add animations:**
   - Blink animation for cursors
   - Pulse animation for emphasis
   - Hover transitions
6. **Implement responsive design:**
   - Mobile-first approach
   - Breakpoints at 640px and 900px
7. **Test accessibility:**
   - Contrast ratios
   - Focus visibility
   - Screen reader compatibility

---

## Files Reference

| File | Purpose |
|------|---------|
| `wwwroot/app.css` | Main stylesheet |
| `Components/Layout/MainLayout.razor.css` | Layout-specific styles |
| `Components/Layout/ReconnectModal.razor.css` | Modal styles |

---

## Browser Support

- Chrome/Edge 90+
- Firefox 88+
- Safari 14+
- Opera 76+

**Note:** CSS variables and modern features require modern browsers. Fallbacks available for older browsers.

---

## License

This style guide is part of the ImgConv project and is licensed under the MIT License.