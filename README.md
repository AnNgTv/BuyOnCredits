# BuyOnCredits (Mua Nợ)

**BuyOnCredits is a Stardew Valley mod for SMAPI** that adds a buy-on-credit (debt) system to in-game shops.

> Target environment: Stardew Valley Android 1.6.15.2 with SMAPI Android 4.3.2.3. Compatibility with other game versions/platforms has not yet been verified.

## Features
- Save-specific debt ledger; default due date is 7 days after purchase.
- Configurable daily interest and whether interest applies before/after the due date.
- Press **O** to open the debt ledger.
- Console commands:
  - `/no xem` — view debts.
  - `/no tra <amount>` — pay a specified amount.
  - `/no trahet` — pay all outstanding debts, up to available gold.
  - `/no hotro` — display the community support Discord invite.
- Payments are allocated interest-first, then principal, starting with the earliest due debt.
- Debt progress, total paid, remaining debt, payment milestones and due/overdue reminders.
- Vietnamese in-game text.

## Configuration
- `DailyInterestPercent` — daily interest percentage.
- `DueDays` — days until a debt is due.
- `AllowCredit` — enable/disable credit purchases.
- `ApplyInterestBeforeDueDate` — apply interest before the due date.
- `ApplyInterestAfterDueDate` — apply interest after the due date.
- `ShowDueReminders` — show due-date reminders.
- `OpenDebtKey` — keybind to open the ledger (default: O).

## Install
1. Build the project with the required Stardew Valley and SMAPI references.
2. Copy the built mod folder (including `BuyOnCredit.dll` and `manifest.json`) into your game's `Mods` folder.
3. Launch Stardew Valley with SMAPI.

**Build and runtime compatibility are not yet confirmed.** The purchase patch uses reflection and needs testing against the exact game and SMAPI assemblies. Back up your save and test on a separate save first.

## Support
Questions, bug reports, and discussion:
**[NIGHTMARE TCYT Support Discord](https://discord.gg/wxCjBBtPYX)**

The invite is also shown in-game with the `/no hotro` command.

## License
MIT. See [LICENSE](LICENSE).
