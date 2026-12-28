# Firewall, ports and your router

A server you can join from the same PC isn't reachable from the internet yet. Two things stand in between: the Windows firewall on the machine and the router in front of it. WindowsGSM handles the first one. The second one is yours.

## The Windows firewall

**Firewall rules** is on for every new server. Before the server starts, WindowsGSM makes sure Windows lets it through, and it does the same the moment you flip the switch.

- For most games, WindowsGSM allows the server's program file. Whatever ports that program opens are reachable.
- For Minecraft, NeoForge and ATM10 it creates two port rules for that one server: TCP for the game port and UDP for the query port. Java itself gets no general exception, because other programs on the machine use Java too. You find these rules in the Windows firewall under the group **WindowsGSM Auto Firewall**.

Turning **Firewall rules** off removes these rules again and WindowsGSM stops creating new ones. Do that if you manage the firewall yourself.

If a rule can't be set, the log shows a line starting with `[ERROR] Firewall rules:`.

## Your router

Your router has one public address for your whole home. When someone connects to it, the router has to know which device the connection is for. That's port forwarding: you tell the router to pass a port on to the PC that runs the server.

The menus differ between router brands, but the steps are always the same:

1. Find the server's ports in WindowsGSM, in the columns **Port** and **Query port**.
2. Open your router's settings in the browser and look for port forwarding, port sharing or NAT.
3. Create a rule for the game port that points to the server PC's local address, the one in the **IP address** column. Do the same for the query port if it's a different number.
4. Choose the protocol the game uses. If you're unsure and the router offers it, pick both TCP and UDP.

These are the ports the servers built into our version start with. If you run two servers of the same game, the second one gets different numbers, so always check the list in WindowsGSM.

| Game | Ports to forward | Protocol |
| --- | --- | --- |
| Arma 3 | 2302 to 2306 | UDP |
| DayZ | 2302 and the query port 2305 | UDP |
| Enshrouded | 15636 and 15637 | UDP |
| Farming Simulator 22 and 25 | 10823 to 10825 | UDP |
| Minecraft, NeoForge, ATM10 | 25565 | TCP |
| Project Zomboid | 16261 and the other UDP ports in your server INI | UDP |
| SCP: Secret Laboratory | 7777 | UDP |
| Valheim | 2456 and 2457 | UDP |
| Garry's Mod and other Source games | 27015 | UDP |

The guide for each game has the details. [Built-in servers](../servers/built-in-servers.md)

Don't forward more than a game needs. In particular, keep RCON and web admin ports closed to the internet unless you know why you need them open.

## Which address do your friends need?

Inside your home network they use the local address from the **IP address** column. From the internet they need your public address plus the port, for example `203.0.113.5:27015`.

To see your public address, select a server and choose **Tools > Steam server list check**. The dialog shows **Public IP**. Your router's status page shows it as well.

Two things can change under you:

- **Your public address.** Many providers assign a new one from time to time. If friends suddenly can't connect, check it again. A dynamic DNS name from your router or a DynDNS service gives them an address that stays the same. With **Discord alerts** you can also have WindowsGSM post the new address to a Discord channel. [Discord alerts](discord-alerts.md)
- **The server PC's local address.** WindowsGSM saves the local address when you install a server. If your router later gives the PC a different one, the server may not start or can't be reached, and the port forwarding points to the wrong device. Reserve a fixed address for the server PC in the router. If it did change, enter the new one under **Edit config**.

## Check that it works

- Ask someone outside your network to connect. Testing your public address from inside your own network fails with many routers even when everything is set up correctly.
- For Steam games, **Tools > Steam server list check** asks Steam whether a server is registered under your public address and query port. `Online` means Steam can see it. The check isn't available for Minecraft.

## When it still doesn't work

- **The server is running, but nobody outside can join.** Go through the router rule again: right port, right protocol, right local address. Then check that **Firewall rules** is on or your own firewall rule exists.
- **You have no public IPv4 address.** Some internet connections share one address between many customers (often called CGNAT or DS-Lite). Port forwarding can't work there. Ask your provider for a public IPv4 address, or rent a server in a data center.
- **Another program uses the port.** The server then fails to start or isn't reachable. Give it a different port under **Edit config** and adjust the router rule.
- **A second firewall.** Security suites often bring their own firewall that WindowsGSM doesn't manage. Allow the server there as well.
