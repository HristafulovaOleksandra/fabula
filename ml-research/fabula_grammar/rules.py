from dataclasses import dataclass, field

GRAMMAR_TAGS = [
    "present_simple",
    "present_continuous",
    "past_simple",
    "past_continuous",
    "present_perfect",
    "past_perfect",
    "future_will",
    "going_to",
    "modal_verbs",
    "passive",
    "conditionals",
    "comparison",
    "relative_clauses",
    "imperative",
    "questions",
    "there_is",
]

TAG_TITLES = {
    "present_simple": "Present Simple",
    "present_continuous": "Present Continuous",
    "past_simple": "Past Simple",
    "past_continuous": "Past Continuous",
    "present_perfect": "Present Perfect",
    "past_perfect": "Past Perfect",
    "future_will": "Future (will)",
    "going_to": "be going to",
    "modal_verbs": "Modal verbs",
    "passive": "Passive",
    "conditionals": "Conditionals",
    "comparison": "Comparatives / Superlatives",
    "relative_clauses": "Relative clauses",
    "imperative": "Imperative",
    "questions": "Questions",
    "there_is": "There is / there are",
}

FUTURE_MODALS = {"will", "'ll", "wo"}
MODAL_LEMMAS = {"can", "could", "may", "might", "must", "should", "would", "shall", "ought", "need"}
CHAIN_DEPRELS = {"aux", "aux:pass", "cop"}
SUBJECT_DEPRELS = {"nsubj", "nsubj:pass", "csubj", "csubj:pass", "expl", "nsubj:outer"}
QUANTITY_COMPARATIVES = {"more", "most", "less", "least", "fewer", "fewest"}
NOT_COMPARISON = {"rather", "else", "further", "farther"}
CONDITION_MARKERS = {"if", "unless"}
IMPERATIVE_OPENERS = {"please", "just", "now", "so", "oh", "well", "ok", "okay", "hey", "and", "but", "then", "never", "always"}

SPACY_DEPRELS = {
    "nsubjpass": "nsubj:pass",
    "csubjpass": "csubj:pass",
    "auxpass": "aux:pass",
    "relcl": "acl:relcl",
    "dobj": "obj",
    "neg": "advmod",
    "ROOT": "root",
}


@dataclass(eq=False)
class Word:
    index: int
    text: str
    lemma: str
    upos: str
    xpos: str
    head: int
    deprel: str
    start: int = -1
    end: int = -1
    children: list["Word"] = field(default_factory=list)

    @property
    def lower(self) -> str:
        return self.text.lower()


@dataclass(eq=False)
class Sentence:
    text: str
    words: list[Word]
    gold_imperative: bool | None = None

    def __post_init__(self) -> None:
        by_index = {word.index: word for word in self.words}
        for word in self.words:
            word.children = []
        for word in self.words:
            parent = by_index.get(word.head)
            if parent is not None and parent is not word:
                parent.children.append(word)
        for word in self.words:
            word.children.sort(key=lambda child: child.index)


def from_spacy(doc) -> Sentence:
    words = [
        Word(
            index=token.i,
            text=token.text,
            lemma=token.lemma_.lower(),
            upos=token.pos_,
            xpos=token.tag_,
            head=token.head.i if token.head.i != token.i else -1,
            deprel=SPACY_DEPRELS.get(token.dep_, token.dep_),
            start=token.idx,
            end=token.idx + len(token.text),
        )
        for token in doc
        if not token.is_space
    ]
    return Sentence(text=doc.text, words=words)


def base_deprel(word: Word) -> str:
    return word.deprel.split(":")[0]


def has_to_infinitive(word: Word) -> bool:
    return any(
        child.deprel == "xcomp" and child.xpos.startswith("VB") and any(grand.xpos == "TO" for grand in child.children)
        for child in word.children
    )


def is_going_to(word: Word) -> bool:
    return word.lemma == "go" and word.xpos == "VBG" and has_to_infinitive(word)


def verb_chain(word: Word) -> list[Word]:
    chain = [child for child in word.children if child.deprel in CHAIN_DEPRELS and child.xpos != "TO" and child.index < word.index]
    if word.xpos.startswith("VB") or word.xpos == "MD":
        chain.append(word)
    return chain


def is_predicate(word: Word) -> bool:
    if word.deprel in CHAIN_DEPRELS:
        return False
    if any(child.deprel in CHAIN_DEPRELS and child.xpos != "TO" for child in word.children):
        return True
    return word.xpos.startswith("VB") or word.xpos == "MD"


def chain_tags(word: Word) -> set[str]:
    chain = verb_chain(word)
    if not chain:
        return set()
    tags: set[str] = set()
    if any(item.deprel == "aux:pass" for item in chain):
        tags.add("passive")
    if is_going_to(word):
        tags.add("going_to")
    if word.lemma == "have" and has_to_infinitive(word):
        tags.add("modal_verbs")
    first = chain[0]
    if first.xpos == "MD":
        tags.add("future_will" if first.lemma in FUTURE_MODALS or first.lower in FUTURE_MODALS else "modal_verbs")
        return tags
    if first.xpos in {"VBP", "VBZ"}:
        tense = "present"
    elif first.xpos == "VBD":
        tense = "past"
    else:
        return tags
    following = chain[1] if len(chain) > 1 else None
    if following is not None and first.lemma == "have" and following.xpos == "VBN":
        if tense == "present" and following.lower == "got" and following is word:
            tags.add("present_simple")
            if has_to_infinitive(word):
                tags.add("modal_verbs")
        else:
            tags.add(f"{tense}_perfect")
    elif following is not None and first.lemma == "be" and following.xpos == "VBG":
        if "going_to" not in tags:
            tags.add(f"{tense}_continuous")
    else:
        tags.add(f"{tense}_simple")
    return tags


def is_imperative_shape(word: Word, sentence: Sentence) -> bool:
    if word.xpos != "VB" or word.deprel not in {"root", "conj", "parataxis"}:
        return False
    if word.deprel == "conj" and word.head >= 0:
        parent = next((item for item in sentence.words if item.index == word.head), None)
        if parent is None or not is_imperative_shape(parent, sentence):
            return False
    if any(base_deprel(child) in {"nsubj", "csubj", "expl"} for child in word.children):
        return False
    chain = verb_chain(word)
    if any(item.xpos == "MD" or item.xpos == "TO" for item in chain):
        return False
    if any(child.xpos == "TO" and child.index < word.index for child in word.children):
        return False
    auxiliaries = [item for item in chain if item is not word]
    if auxiliaries and not all(item.lemma == "do" for item in auxiliaries):
        return False
    before = [item for item in sentence.words if item.index < word.index and item.upos != "PUNCT"]
    leading = [item for item in before if item not in auxiliaries and base_deprel(item) not in {"advmod", "discourse", "vocative", "cc", "mark"}]
    if any(item.lower not in IMPERATIVE_OPENERS and base_deprel(item) not in {"advmod", "discourse", "vocative", "cc"} for item in leading):
        return False
    return True


def comparison_words(sentence: Sentence) -> list[Word]:
    found = []
    for word in sentence.words:
        if word.xpos not in {"JJR", "JJS", "RBR", "RBS"} or word.lower in NOT_COMPARISON:
            continue
        if word.lower in QUANTITY_COMPARATIVES:
            parent = next((item for item in sentence.words if item.index == word.head), None)
            if parent is None or parent.upos not in {"ADJ", "ADV"}:
                continue
        found.append(word)
    return found


def find(sentence: Sentence, index: int) -> Word | None:
    return next((item for item in sentence.words if item.index == index), None)


def tag_span(tag: str, word: Word, chain: list[Word]) -> list[Word]:
    if tag == "modal_verbs":
        modal = [item for item in chain if item.xpos == "MD"]
        if word.lemma == "have" and has_to_infinitive(word):
            modal += [word] + [grand for child in word.children if child.deprel == "xcomp" for grand in child.children if grand.xpos == "TO"]
        return modal
    if tag == "going_to":
        infinitives = [child for child in word.children if child.deprel == "xcomp" and child.xpos.startswith("VB")]
        return chain + [grand for child in infinitives for grand in child.children if grand.xpos == "TO"] + infinitives
    if tag == "future_will":
        return chain
    return [item for item in chain if item.xpos != "MD"]


def tag_words(sentence: Sentence, use_gold_imperative: bool = False) -> dict[str, list[Word]]:
    found: dict[str, list[Word]] = {}

    def add(tag: str, words: list[Word]) -> None:
        found[tag] = found.get(tag, []) + words

    imperative_words = [word for word in sentence.words if is_imperative_shape(word, sentence)]
    for word in sentence.words:
        if is_predicate(word) and word not in imperative_words:
            chain = verb_chain(word)
            for tag in chain_tags(word):
                add(tag, tag_span(tag, word, chain))
        if word.deprel == "acl:relcl":
            markers = [child for child in word.children if child.xpos in {"WDT", "WP", "WP$", "WRB"} or (child.lower == "that" and child.index < word.index)]
            add("relative_clauses", markers or [word])
        if word.deprel == "expl" and word.lower == "there":
            verb = find(sentence, word.head)
            add("there_is", [word] + ([verb] if verb is not None else []))
        if base_deprel(word) == "advcl":
            markers = [child for child in word.children if child.deprel == "mark" and child.lower in CONDITION_MARKERS]
            if markers:
                add("conditionals", markers)
    for word in comparison_words(sentence):
        parent = find(sentence, word.head) if word.lower in QUANTITY_COMPARATIVES else None
        add("comparison", [word] + ([parent] if parent is not None else []))
    if "?" in sentence.text:
        add("questions", [word for word in sentence.words if "?" in word.text])
    if use_gold_imperative and sentence.gold_imperative is not None:
        imperative = sentence.gold_imperative
    else:
        imperative = bool(imperative_words)
    if imperative:
        add("imperative", [item for word in imperative_words for item in verb_chain(word)])
    return found


def sentence_tags(sentence: Sentence, use_gold_imperative: bool = False) -> set[str]:
    return set(tag_words(sentence, use_gold_imperative))


def tag_vector(tags: set[str]) -> list[int]:
    return [int(tag in tags) for tag in GRAMMAR_TAGS]
