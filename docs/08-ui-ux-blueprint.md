# 08 — UI/UX Blueprint

## Visual direction
- Clean, professional enterprise interface.
- White/light neutral working canvas with navy and electric-blue/cyan accents.
- Strong hierarchy, restrained color, consistent spacing and typography.
- Dense data tables remain readable; avoid decorative clutter.
- Reuse NERP brand assets consistently; do not redesign the identity ad hoc.

## Desktop interaction
- WPF + MVVM.
- Keyboard-first workflow for sales, purchasing, warehouse, and finance.
- Search, filters, saved views, column configuration, server-side paging.
- Clear focus order and shortcuts.
- Async operations with cancellation and progress feedback.

## Required states
Every major screen must design:
- Initial/loading.
- Empty/no results.
- Validation error.
- Permission denied.
- Network unavailable.
- Stale/offline data.
- Sync pending/conflict.
- Server error/retry.
- Success/posted/locked state.

## Data-entry principles
- Validate close to the field and on server.
- Preserve user input after recoverable errors.
- Distinguish draft, submitted, approved, posted, reversed, and closed.
- Show financial totals, tax, discount, and rounding transparently.
- Require confirmation for irreversible/high-impact actions.

## Accessibility
Support keyboard navigation, readable contrast, scalable text where practical, clear labels, and non-color-only status indicators.
