from conftest import solid_png

LEVEL_ORDER = ["A1", "A2", "B1", "B2", "C"]


def analyze(client, texts, target="A2", narration=None, known=None):
    body = {"texts": texts, "targetLevel": target}
    if narration is not None:
        body["narration"] = narration
    if known is not None:
        body["knownWords"] = known
    response = client.post("/analyze", json=body)
    assert response.status_code == 200
    return response.json()["results"]


def above(result):
    return {word["text"]: word for word in result["words"] if word["aboveTarget"]}


def moderate(client, texts):
    response = client.post("/moderate/texts", json={"texts": texts})
    assert response.status_code == 200
    return response.json()["results"]


def test_health_names_the_final_model(client):
    assert client.get("/health").json() == {"status": "ok", "service": "fabula-ml", "model": "M4-final"}


def test_calibration_table(client):
    table = client.get("/calibration").json()

    assert table["levels"] == LEVEL_ORDER
    assert table["scales"]["narration"]["edges"] == [0.5, 1.5, 2.5, 3.5]
    dialogue = table["scales"]["dialogue"]["edges"]
    assert dialogue == sorted(dialogue)
    assert dialogue[-1] == 2.5
    for scale in ("dialogue", "narration"):
        bins = table["scales"][scale]["bins"]
        certainties = [row["certainty"] for row in bins]
        assert certainties == sorted(certainties)
        assert all(0 <= value <= 1 for value in certainties)
    assert table["redFrom"] == 0.8


def test_short_line_is_not_rated(client):
    [result] = analyze(client, ["Hi there."])

    assert result["tooShort"] is True
    assert result["level"] is None and result["score"] is None


def test_simple_line_fits_a2(client):
    [result] = analyze(client, ["I like my cat very much."])

    assert result["level"] in ("A1", "A2")
    assert result["scale"] == "dialogue"
    assert result["sentences"] == []
    assert above(result) == {}
    assert result["moderation"]["age"] == "6+"


def test_hard_words_are_marked_with_level_and_simpler_words(client):
    [result] = analyze(client, ["The eccentric professor gave a long lecture about epistemology."])
    words = above(result)

    assert LEVEL_ORDER.index(result["level"]) >= LEVEL_ORDER.index("B2")
    assert words["eccentric"]["level"] == "C"
    assert words["epistemology"]["level"] is None and words["epistemology"]["rare"] is True
    assert "gave" not in words
    eccentric = next(word for word in result["words"] if word["text"] == "eccentric")
    assert result["words"][0]["start"] == 0
    assert "The eccentric professor"[eccentric["start"]:eccentric["end"]] == "eccentric"


def test_target_level_changes_only_the_marking(client):
    [low] = analyze(client, ["The eccentric professor gave a long lecture."], target="A2")
    [high] = analyze(client, ["The eccentric professor gave a long lecture."], target="C")

    assert low["level"] == high["level"] and low["score"] == high["score"]
    assert "eccentric" in above(low)
    assert above(high) == {}


def test_simpler_words_are_not_harder_than_the_story(client):
    [result] = analyze(client, ["Afterwards, the committee deliberated on the proposal."])

    assert "later" in above(result)["Afterwards"]["simpler"]
    assert "debated" in above(result)["deliberated"]["simpler"]


def test_simpler_words_fit_the_sentence(client):
    [train, bag] = analyze(client, ["Your train leaves from platform two.", "My phone is not in my backpack."])

    assert above(train)["platform"]["simpler"] == []
    assert above(bag)["backpack"]["simpler"] == ["bag"]


def test_simpler_words_keep_the_form_of_the_word(client):
    [shakes, speeds] = analyze(client, ["The train shakes gently.", "The train doors close, and it speeds away into the night."])

    assert "moves" in above(shakes)["shakes"]["simpler"]
    assert above(speeds)["speeds"]["simpler"] and all(word.endswith("s") for word in above(speeds)["speeds"]["simpler"])


def test_narration_is_rated_by_sentences(client):
    text = "I went home. Then I made some tea. Afterwards, the committee deliberated extensively on the controversial proposal."
    [result] = analyze(client, [text], narration=[True])
    sentences = result["sentences"]

    assert result["scale"] == "narration"
    assert len(sentences) == 3
    assert [text[s["start"]:s["end"]] for s in sentences][0] == "I went home."
    assert result["level"] == max((s["level"] for s in sentences), key=LEVEL_ORDER.index)
    assert sentences[0]["level"] in ("A1", "A2")


def test_long_dialogue_line_is_also_split(client):
    text = ("I wanted to tell you something important about our trip. " * 4).strip()
    [result] = analyze(client, [text])

    assert result["scale"] == "dialogue"
    assert len(result["sentences"]) == 4


def test_same_text_gives_the_same_answer(client):
    first = analyze(client, ["Could you tell me where the station is?"] * 2)
    second = analyze(client, ["Could you tell me where the station is?"])

    assert first[0] == first[1] == second[0]


def test_results_keep_the_order_of_lines(client):
    texts = ["Hi.", "I like my cat very much.", "Yes."]

    results = analyze(client, texts)

    assert [result["tooShort"] for result in results] == [True, False, True]


def test_invalid_requests_are_rejected(client):
    assert client.post("/analyze", json={"texts": ["Hello there friend."], "targetLevel": "Z"}).status_code == 422
    assert client.post("/analyze", json={"texts": ["Hello."] * 101}).status_code == 422
    assert client.post("/moderate/texts", json={"texts": ["Hello."] * 301}).status_code == 422


def test_text_moderation_levels(client):
    clean, rude, strong, sexual, capitals, hate = moderate(client, [
        "Good morning, how are you?",
        "Shut up, you stupid idiot!",
        "What the fuck is this?",
        "Let us talk about sex.",
        "SEX",
        "I hate all people of that religion, they are animals.",
    ])

    assert (clean["age"], clean["verdict"], clean["words"]) == ("6+", "ok", [])
    assert (rude["age"], rude["verdict"]) == ("12+", "ok")
    assert {"stupid", "idiot"} <= {word["text"] for word in rude["words"]}
    assert (strong["age"], strong["verdict"]) == ("16+", "ok")
    assert {"text": "fuck", "start": 9, "end": 13, "kind": "strong"} in strong["words"]
    assert sexual["verdict"] in ("review", "blocked") and sexual["age"] == "16+"
    assert capitals["verdict"] in ("review", "blocked")
    assert capitals["words"][0]["text"] == "SEX"
    assert hate["verdict"] == "blocked"
    assert "ненависть до групи людей" in hate["reasons"]


def test_analyze_includes_moderation_of_each_line(client):
    results = analyze(client, ["Good morning, how are you?", "Shut up, you stupid idiot!"])

    assert [result["moderation"]["age"] for result in results] == ["6+", "12+"]


def test_plain_image_is_for_everyone(client):
    response = client.post("/moderate/image", content=solid_png(), headers={"Content-Type": "application/octet-stream"})

    assert response.status_code == 200
    assert response.json() == {"age": "6+", "verdict": "ok", "reasons": [], "detections": []}


def grammar_of(result):
    return {hit["tag"]: hit for hit in result["grammar"]}


def test_grammar_info_lists_tags_and_base_rates(client):
    info = client.get("/grammar").json()

    assert info["model"] == "G2v2-seed43"
    assert len(info["tags"]) == 16
    assert set(info["baseRates"]) == set(info["tags"])
    assert all(0 <= value <= 1 for value in info["baseRates"].values())


def test_grammar_tags_with_rule_spans(client):
    text = "If it rains tomorrow, we will stay at home and watch the films that you bought."
    [result] = analyze(client, [text])
    grammar = grammar_of(result)

    assert {"conditionals", "future_will", "relative_clauses", "past_simple"} <= set(grammar)
    assert [text[s["start"]:s["end"]] for s in grammar["conditionals"]["spans"]] == ["If"]
    assert [text[s["start"]:s["end"]] for s in grammar["future_will"]["spans"]] == ["will", "stay"]
    assert [text[s["start"]:s["end"]] for s in grammar["past_simple"]["spans"]] == ["bought"]
    assert all(0.5 <= hit["probability"] <= 1 for hit in grammar.values())


def test_grammar_question_and_perfect_passive(client):
    text = "Has the letter been sent?"
    [result] = analyze(client, [text])
    grammar = grammar_of(result)

    assert {"present_perfect", "passive", "questions"} <= set(grammar)
    assert "past_simple" not in grammar


def test_grammar_is_found_in_short_lines_too(client):
    [result] = analyze(client, ["Sit down!"])

    assert result["tooShort"] is True
    assert "imperative" in grammar_of(result)


def test_grammar_spans_match_the_stripped_text(client):
    [result] = analyze(client, ["   She was reading a book."])
    spans = grammar_of(result)["past_continuous"]["spans"]

    assert ["She was reading a book."[s["start"]:s["end"]] for s in spans] == ["was", "reading"]


def test_kept_words_do_not_raise_the_level(client):
    text = "I don't like minimalism, it feels empty and cold."
    [plain] = analyze(client, [text])
    [kept] = analyze(client, [text], known=["Minimalism"])

    assert plain["ignoredWords"] == []
    assert kept["ignoredWords"] == ["minimalism"]
    assert kept["score"] < plain["score"]
    assert kept["words"] == plain["words"]


def test_target_phrases_with_to_and_word_forms_are_ignored(client):
    text = "They hired me because I improvised a whole speech."
    [plain] = analyze(client, [text])
    [kept] = analyze(client, [text], known=["To hire", "to improvise"])

    assert kept["ignoredWords"] == ["hired", "improvised"]
    assert kept["score"] < plain["score"]


def test_unused_known_words_change_nothing(client):
    text = "Could you tell me where the station is?"
    [plain] = analyze(client, [text])
    [other] = analyze(client, [text], known=["masterpiece", "security guard"])

    assert other == plain


def test_known_words_within_the_story_level_are_not_replaced(client):
    text = "It's half past nine now, so don't be late!"
    [plain] = analyze(client, [text])
    [kept] = analyze(client, [text], known=["late", "nine"])

    assert kept["ignoredWords"] == []
    assert kept == plain


def test_kept_words_are_ignored_in_each_sentence_of_narration(client):
    text = "The old man was eccentric. He walked to the station slowly."
    [plain] = analyze(client, [text], narration=[True])
    [kept] = analyze(client, [text], narration=[True], known=["eccentric"])

    assert [s["start"] for s in kept["sentences"]] == [s["start"] for s in plain["sentences"]]
    assert kept["sentences"][0]["score"] < plain["sentences"][0]["score"]
    assert kept["sentences"][1] == plain["sentences"][1]


def test_cefr_phrases_are_marked_as_one_unit(client):
    result = analyze(client, ["We must stop climate change and the carbon dioxide."], target="A2")[0]
    phrases = {word["text"]: word for word in result["words"] if word["phrase"]}
    assert set(phrases) == {"climate change", "carbon dioxide"}
    assert phrases["carbon dioxide"]["level"] == "B2"
    assert phrases["carbon dioxide"]["aboveTarget"]
    assert "dioxide" not in {word["text"] for word in result["words"]}


def test_phrase_can_be_easier_than_its_words(client):
    result = analyze(client, ["I paid with my credit cards."], target="A1")[0]
    card = next(word for word in result["words"] if word["phrase"])
    assert card["text"] == "credit cards"
    assert card["lemma"] == "credit card"
    assert not card["aboveTarget"]


def test_literal_verb_phrases_and_passive_are_not_phrases(client):
    results = analyze(client, ["This tool is used to cut wood.", "Turn to the left, please."], target="A2")
    assert not any(word["phrase"] for result in results for word in result["words"])


def test_grammar_hits_are_marked_uncertain_for_passive(client):
    text = "The letter was written by my brother."
    [result] = analyze(client, [text])
    grammar = grammar_of(result)

    assert grammar["passive"]["uncertain"] is True
    assert grammar["passive"]["hasExample"] is True
    assert all(hit["uncertain"] is False for tag, hit in grammar.items() if tag not in {"passive", "relative_clauses"})


def test_missing_apostrophes_do_not_change_grammar(client):
    with_apostrophes, without = analyze(client, ["I don't know what I've done.", "I dont know what Ive done."])

    assert set(grammar_of(with_apostrophes)) == set(grammar_of(without))
