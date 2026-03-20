# DTSCO_HANDLER

**Delete Telemetry Spyware Crap Overhead**

A Windows 11 system control tool that gives you back your privacy, performance, and control. Cyberpunk-themed GUI with full CLI support.

## What It Does

DTSCO_HANDLER scans your Windows system, identifies bloatware, telemetry, and spyware, then lets you disable, block, or remove it — with full safety checks and one-click restore.

### Core Features
- **System Scanner** — Scans services, scheduled tasks, registry, AppX packages, firewall rules, startup items
- **Smart Codex** — JSON-driven database of known bloat. Update without recompiling
- **Nuke Bloat** — One button to disable all known Microsoft telemetry and bloatware
- **Dry Run Preview** — See exactly what will happen before any action is taken
- **Dependency Graph** — Checks service dependencies before disabling to prevent breaking your system
- **App Protection** — System-critical apps can never be accidentally deleted
- **Backup & Restore** — Full backup before every action. One-click restore
- **Enforcer** — Keeps disabled items dead. Survives reboots via scheduled task
- **Update Guard** — Detects when Windows Update re-enables telemetry and offers to re-disable

### Plugins
- **Hosts Blocker** — Blocks 44+ telemetry domains at DNS level
- **Privacy Hardener** — 19 privacy registry tweaks (location, camera, mic, ads, activity history, etc.)
- **Disk Cleaner** — Cleans temp files, caches, logs, prefetch, update cache
- **Startup Optimizer** — Analyzes boot impact of startup items
- **Network Monitor** — Shows active connections, flags suspicious telemetry traffic
- **System Diagnostics** — 30 diagnostic tools (disk health, RAM info, driver info, event logs, etc.)
- **Deep Scan** — Heuristic scoring engine that finds unknown threats (checks binary paths, digital signatures, network activity, file dates, task frequency)

### Built-in Terminal
Full CLI accessible from within the GUI. Tab autocomplete, command history, color-coded output.

### CLI (25+ Commands)
```
--scan                   Scan system against codex
--deep-scan              Heuristic scan for unknown threats
--nuke-bloat             Disable ALL active bloat items
--disable <name>         Disable a specific item
--enable <name>          Re-enable an item
--status                 Quick system status
--list [filter]          List items (bloat|grey|active|disabled)
--net-monitor            Scan network connections
--hosts-block            Block telemetry domains in hosts file
--privacy-scan           Check privacy settings
--privacy-harden         Apply all privacy tweaks
--disk-scan              Scan reclaimable disk space
--disk-clean             Clean temp/cache/logs
--startup-scan           Analyze startup items
--diagnostics            Full system diagnostics report
--deps <service>         Show dependency tree
--deps-check <service>   Check if safe to disable
--kill <process>         Kill a process
--restart-explorer       Restart explorer
--enforce                Run enforcement pass
--export <path>          Export config
--import <path>          Import config
--codex-update <url>     Fetch codex from URL
--hosts-unblock          Remove hosts blocks
--hosts-status           Show blocked domains
--help                   Show all commands
```

## Requirements
- Windows 10/11
- .NET 10 Runtime (included in self-contained build)
- Run as Administrator

## Installation

### Option 1: Download Release
Download the latest release zip, extract, run `DTSCO_HANDLER.exe` as Administrator.

### Option 2: Build from Source
```bash
git clone https://github.com/mr22ongit/DTSCO_HANDLER.git
cd DTSCO_HANDLER
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

## How It Works

1. **Scan** — Click "Scan System" or run `--scan`. DTSCO reads your system state against its codex database.
2. **Review** — Items are color-coded: red = active bloat, cyan = already disabled, amber = grey (your choice).
3. **Act** — Disable selected items, nuke all bloat, or use individual plugins.
4. **Protect** — Enforcer runs in background keeping disabled items dead. Update Guard catches Windows reverting changes.

## Safety

- **Dry run preview** before every action — see exactly what will happen
- **Dependency graph** — warns if disabling a service will break other services
- **App protection** — system-critical apps (Store, Terminal, Calculator, runtimes) can never be deleted
- **Full backup** before every action — one-click restore
- **Categories**: BLOAT (safe to kill), GREY (you decide), CORE (never touched), USER (your apps, never touched)

## Tech Stack
- C# / .NET 10
- WinForms (self-contained, no runtime install needed)
- JSON codex (updatable without recompiling)
- Plugin architecture (extensible via DLL)

## Support This Project

If DTSCO_HANDLER helped you, consider buying me a coffee:

[![Buy Me A Coffee](https://img.shields.io/badge/Buy%20Me%20A%20Coffee-support-yellow)](https://buymeacoffee.com/mr22ongit)

## License
MIT License — do whatever you want with it.
