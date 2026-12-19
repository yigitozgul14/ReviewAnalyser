"""Writes parity.json: hand-written reviews with their embeddings and the decisions Python makes for them.

Usage (from the repository root, with Foundry Local serving the embedding model):
    python tests/ReviewAnalysis.Infrastructure.Tests/ParityFixture/generate.py http://127.0.0.1:<port>
Needs numpy and scikit-learn. No real review text is used.
"""
import json
import re
import sys
import urllib.request
from pathlib import Path

import numpy as np
from sklearn.linear_model import LogisticRegression

FOLDER = Path(__file__).parent
MODEL = FOLDER.parents[2] / "validation" / "veri" / "model.json"

REVIEWS = [
    ("Crashes constantly", "The app freezes and then closes every time I open a file."),
    ("So slow", "It takes forever to load the home page and scrolling is laggy."),
    ("Locked out", "I cannot log in anymore. The verification code never arrives."),
    ("Too expensive", "The subscription price doubled and I was charged twice without a refund."),
    ("Confusing", "The new layout is cluttered and the menus are hard to find."),
    ("No help", "Customer service never replied to my three messages."),
    ("Lost my notes", "After the update all my notes disappeared and nothing syncs with my tablet."),
    ("Bad answers", "The AI keeps giving wrong answers and refuses simple questions."),
    ("Needs dark mode", "Please add a dark theme, and bring back the calendar widget."),
    ("Ads everywhere", "There is a full screen ad after every tap and endless pop-ups."),
    ("Love it", "Best app I have used this year, it makes my day easier."),
    ("Okay", "It does what it says."),
    ("Broken login", "The login button gives an error, and support does not answer my emails."),
    ("Paywall", "Every useful feature is behind a premium plan now and the app still shows ads."),
    ("Slow and buggy", "Very slow since the last version, and it crashes when I upload photos."),
    ("Cancel", "I tried to cancel my plan but there is no option to do it, and nobody in support helps."),
    # Words that match a rule although nothing is wrong: the embedding has to outweigh the rule.
    ("Great design", "The interface is beautiful and it never crashes. Worth the money."),
    # No keyword matches: only the embedding can decide.
    ("Unusable", "Tapping the send button does nothing at all, the screen just stays blank."),
    ("Line breaks", "First it logs me out.\n\nThen it   asks for my password again.\n- every single day"),
    # Longer than 560 characters with emojis before the cut, so .NET and Python must cut at the same character.
    # The login problem comes after the cut and must not be seen.
    ("Long one \U0001F600", "\U0001F621\U0001F62D " * 20 + "The screen freezes while I edit a page. " * 12
     + "I cannot sign in with my password."),
]


def to_model_text(title, content):
    # Same as training: whitespace collapsed (1_ayir.py), then the first 560 characters.
    return " ".join(f"{title}. {content}".split())[:560]


def embed(server, inputs):
    body = json.dumps({"model": "qwen3-embedding-0.6b-cuda-gpu", "input": inputs}).encode()
    request = urllib.request.Request(server + "/v1/embeddings", body, {"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=120) as response:
        data = json.load(response)["data"]
    return [item["embedding"] for item in sorted(data, key=lambda item: item["index"])]


def to_logistic_regression(category):
    regression = LogisticRegression()
    regression.classes_ = np.array([False, True])
    regression.coef_ = np.array([category["agirliklar"]])
    regression.intercept_ = np.array([category["sabit"]])
    return regression


def main(server):
    model = json.loads(MODEL.read_text(encoding="utf-8"))
    categories = model["konular"]
    texts = [to_model_text(title, content) for title, content in REVIEWS]

    embeddings = []
    for start in range(0, len(texts), 16):
        embeddings += embed(server, [model["talimat"] + text for text in texts[start:start + 16]])
    # Rounded first, so Python decides on exactly the numbers stored in the file.
    embeddings = np.round(np.array(embeddings), 6)

    rules = np.array([[bool(re.search(c["kural"], text, re.I)) for c in categories] for text in texts])
    normalized = embeddings / np.linalg.norm(embeddings, axis=1, keepdims=True)
    features = np.hstack([normalized, model["kuralAgirligi"] * rules])
    probabilities = np.stack(
        [to_logistic_regression(c).predict_proba(features)[:, 1] for c in categories], axis=1)
    decisions = probabilities > model["esik"]

    codes = [c["kod"] for c in categories]
    cases = [
        {
            "title": title,
            "content": content,
            "modelInput": model["talimat"] + text,
            "ruleCodes": [code for code, hit in zip(codes, rules[i]) if hit],
            "categoryCodes": [code for code, hit in zip(codes, decisions[i]) if hit],
            "embedding": embeddings[i].tolist(),
        }
        for i, ((title, content), text) in enumerate(zip(REVIEWS, texts))
    ]
    (FOLDER / "parity.json").write_text(
        "[\n" + ",\n".join(json.dumps(case) for case in cases) + "\n]\n", encoding="utf-8")

    for case, row in zip(cases, probabilities):
        print(f"{case['title'][:16]:18} rules={','.join(case['ruleCodes']):10} "
              f"categories={','.join(case['categoryCodes']):8} closest to threshold={min(abs(row - model['esik'])):.3f}")


if __name__ == "__main__":
    main(sys.argv[1])
