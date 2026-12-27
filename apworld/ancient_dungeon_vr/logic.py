"""Printable rules: each rule is a function of the state together with the same logic written out, so the
logic review (tools/logic_review.py, the "Logic" tabs of the group's sheet) is generated from the rules the
generator actually uses.

Notation, as in the Hollow Knight randomizer's logic files:
    A + B        both
    A | B        either (+ binds tighter: A + B | C means (A + B) | C; parentheses are always written out)
    Item>=n      at least n copies of an item (a bare item name means one copy)
    [Region]     the region can be reached (see the Regions tab for what that takes)
    Name>=n      a named count, such as "Tier 3 relics>=20": how many members of the group (listed in the
                 review, each with its own rule) are true
"""
from __future__ import annotations

from collections.abc import Callable, Iterable, Sequence

from BaseClasses import CollectionState

StateFn = Callable[[CollectionState], bool]


class Rule:
    __slots__ = ("fn", "text", "op", "parts")

    def __init__(self, fn: StateFn, text: str, op: str = "atom", parts: Sequence[Rule] = ()) -> None:
        self.fn, self.text, self.op, self.parts = fn, text, op, tuple(parts)

    def __call__(self, state: CollectionState) -> bool:
        return self.fn(state)

    def __and__(self, other: Rule) -> Rule:
        return all_of([self, other])

    def __or__(self, other: Rule) -> Rule:
        return any_of([self, other])

    def __repr__(self) -> str:
        return f"Rule({self.text})"


ALWAYS = Rule(lambda state: True, "always", "true")


def _flatten(rules: Iterable[Rule], op: str) -> list[Rule]:
    flat: list[Rule] = []
    seen: set[str] = set()
    for rule in rules:
        for part in (rule.parts if rule.op == op else (rule,)):
            if part.text not in seen:  # the same requirement twice (quest chains) is written once
                seen.add(part.text)
                flat.append(part)
    return flat


def all_of(rules: Iterable[Rule]) -> Rule:
    flat = _flatten((r for r in rules if r.op != "true"), "and")
    if not flat:
        return ALWAYS
    if len(flat) == 1:
        return flat[0]
    fns = tuple(r.fn for r in flat)
    if len(fns) == 2:
        a, b = fns
        fn: StateFn = lambda state: a(state) and b(state)
    else:
        fn = lambda state: all(f(state) for f in fns)
    text = " + ".join(f"({r.text})" if r.op == "or" else r.text for r in flat)
    return Rule(fn, text, "and", flat)


def any_of(rules: Iterable[Rule]) -> Rule:
    rules = list(rules)
    if any(r.op == "true" for r in rules):
        return ALWAYS
    flat = _flatten(rules, "or")
    if not flat:
        raise ValueError("any_of() needs at least one rule")
    if len(flat) == 1:
        return flat[0]
    fns = tuple(r.fn for r in flat)
    if len(fns) == 2:
        a, b = fns
        fn: StateFn = lambda state: a(state) or b(state)
    else:
        fn = lambda state: any(f(state) for f in fns)
    text = " | ".join(f"({r.text})" if r.op == "and" else r.text for r in flat)
    return Rule(fn, text, "or", flat)


def has(item: str, player: int, count: int = 1) -> Rule:
    if count <= 0:
        return ALWAYS
    return Rule(lambda state: state.has(item, player, count), item if count == 1 else f"{item}>={count}")


def reach(region: str, player: int) -> Rule:
    return Rule(lambda state: state.can_reach_region(region, player), f"[{region}]")


def at_least(name: str, count: int, members: Sequence[Rule], groups: dict[str, list[str]] | None = None) -> Rule:
    """At least `count` of the member rules hold, written "name>=count"; the members go into `groups` for
    the review."""
    fns = tuple(m.fn for m in members)
    if groups is not None:
        groups[name] = [m.text for m in members]
    return Rule(lambda state: sum(f(state) for f in fns) >= count, f"{name}>={count}")
