"""
gemini_qa.py — Magicka FirstPersonMod QA Assistant
Анализирует NativeHandsProbe.log и enclosure_checks.log через Gemini API.

Использование:
  python tools/gemini_qa.py                          # интерактивный чат
  python tools/gemini_qa.py --log path/to/probe.log  # явный путь к логу
  python tools/gemini_qa.py --ask "Есть ли NDC вне экрана?"

Требует: pip install google-genai>=2.30.1
API ключ:  set GEMINI_API_KEY=...  (или файл .env в папке мода)
"""

from __future__ import annotations

import argparse
import os
import sys
import pathlib
import textwrap
from typing import Optional

# --- зависимость -----------------------------------------------------------
try:
    from google import genai
except ImportError:
    sys.exit("Установи SDK: pip install -U google-genai>=2.30.1")

# --- пути по умолчанию -----------------------------------------------------
_HERE = pathlib.Path(__file__).parent.parent  # FirstPersonMod/

DEFAULT_PROBE_LOG   = _HERE / "research/r7_native_hands/stage_anchor/game_test/NativeHandsProbe.log"
DEFAULT_ENCLOSURE   = _HERE / "rebuild_all/enclosures/enclosure_checks.log"
DEFAULT_INTEGRATION = _HERE / "research/r7_native_hands/INTEGRATION_PLAN_RU.md"

MODEL = "gemini-3.8-flash"

# ---------------------------------------------------------------------------

SYSTEM_PROMPT = textwrap.dedent("""\
    Ты QA-ассистент для Magicka FirstPersonMod — XNA 3.1 / CLR 2.0 / Mono.Cecil мода с
    первым лицом для игры Magicka 1.10.4.2.

    Контекст проекта:
    - Пространства имён: MagickaFirstPerson, FirstPersonMod.Research.Hands
    - Ключевые классы: RuntimeHooks, NativeHandsCandidate, NativeGeometryProbe,
      NativeArmSubsetTrial, NativeStaffTrial, NativeViewmodelAnchor, NativePoseDiagnostics
    - Скелет: 28 костей (polySurface147), кости рук: LeftForeArm/LeftHand/LeftAttach
      и RightForeArm/RightHand/RightAttach
    - Порог весов MinArmVertexWeight=0.55, ожидаемое число треугольников: 146 на руку
    - NDC-координаты: в диапазоне (-1,1)×(-1,1) = в кадре; вне = проблема клипинга
    - ProbeOnly=true → только лог, без рисования. F9 включает viewmodel.
    - Игра НЕ запускается агентом без явной фразы «Внимание: запускаю игру»

    Правила ответов:
    - Отвечай конкретно: числа, имена костей, статусы PASS/FAIL/WARNING
    - Если в логе чего-то нет — явно скажи «не найдено в логе»
    - Не придумывай данные, которых нет в переданных файлах
    - Код-предложения пиши в C# (CLR 2.0, без LINQ, без var в foreach)
""")


def _load_text(path: pathlib.Path, label: str) -> str | None:
    if not path.exists():
        print(f"[warn] {label} не найден: {path}", file=sys.stderr)
        return None
    text = path.read_text(encoding="utf-8", errors="replace")
    print(f"[info] Загружен {label}: {len(text):,} байт", file=sys.stderr)
    return text


def _build_context(probe_log: str | None, enclosure_log: str | None,
                   integration_plan: str | None) -> str:
    parts = []
    if probe_log:
        parts.append(f"### NativeHandsProbe.log\n```\n{probe_log[:40000]}\n```")
    if enclosure_log:
        parts.append(f"### enclosure_checks.log\n```\n{enclosure_log[:20000]}\n```")
    if integration_plan:
        parts.append(f"### INTEGRATION_PLAN_RU.md\n{integration_plan[:10000]}")
    return "\n\n".join(parts)


def run_chat(probe_path: pathlib.Path, enclosure_path: pathlib.Path,
             plan_path: pathlib.Path, one_shot_question: str | None) -> None:

    api_key = os.environ.get("GEMINI_API_KEY")
    if not api_key:
        # попробуем .env рядом с модом
        env_file = _HERE / ".env"
        if env_file.exists():
            for line in env_file.read_text().splitlines():
                if line.startswith("GEMINI_API_KEY="):
                    api_key = line.split("=", 1)[1].strip().strip('"\'')
    if not api_key:
        sys.exit(
            "Нет GEMINI_API_KEY.\n"
            "  set GEMINI_API_KEY=AIza...  — или добавь в FirstPersonMod/.env"
        )

    client = genai.Client(api_key=api_key)

    probe_text      = _load_text(probe_path, "NativeHandsProbe.log")
    enclosure_text  = _load_text(enclosure_path, "enclosure_checks.log")
    plan_text       = _load_text(plan_path, "INTEGRATION_PLAN_RU.md")

    context_block = _build_context(probe_text, enclosure_text, plan_text)

    # Первый запрос включает контекст (stateful conversation)
    first_input = (
        f"{context_block}\n\n"
        "Файлы загружены. Жду вопросов по логам и плану."
    ) if context_block else "Файлы логов не найдены — отвечу только по общему знанию о проекте."

    print("[Gemini QA] Инициализация...", file=sys.stderr)

    # --- создаём первый turn с контекстом ---
    seed = client.interactions.create(
        model=MODEL,
        system_instruction=SYSTEM_PROMPT,
        input=first_input,
        store=True,
    )
    prev_id = seed.id
    print(f"[Gemini QA] Сессия готова. Задавай вопросы (Ctrl-C для выхода).\n",
          file=sys.stderr)

    if one_shot_question:
        # режим одного вопроса
        resp = client.interactions.create(
            model=MODEL,
            system_instruction=SYSTEM_PROMPT,
            input=one_shot_question,
            previous_interaction_id=prev_id,
        )
        print(resp.output_text)
        return

    # --- интерактивный чат ---
    while True:
        try:
            question = input("QA> ").strip()
        except (KeyboardInterrupt, EOFError):
            print("\nВыход.")
            break
        if not question:
            continue
        if question.lower() in ("exit", "quit", "выход"):
            break

        resp = client.interactions.create(
            model=MODEL,
            system_instruction=SYSTEM_PROMPT,
            input=question,
            previous_interaction_id=prev_id,
        )
        prev_id = resp.id
        print(f"\n{resp.output_text}\n")


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Magicka FirstPersonMod QA Assistant (Gemini API)"
    )
    parser.add_argument(
        "--log", type=pathlib.Path, default=DEFAULT_PROBE_LOG,
        help="Путь к NativeHandsProbe.log"
    )
    parser.add_argument(
        "--enclosure", type=pathlib.Path, default=DEFAULT_ENCLOSURE,
        help="Путь к enclosure_checks.log"
    )
    parser.add_argument(
        "--plan", type=pathlib.Path, default=DEFAULT_INTEGRATION,
        help="Путь к INTEGRATION_PLAN_RU.md"
    )
    parser.add_argument(
        "--ask", type=str, default=None,
        help="Один вопрос (не интерактивно)"
    )
    args = parser.parse_args()

    run_chat(args.log, args.enclosure, args.plan, args.ask)


if __name__ == "__main__":
    main()
