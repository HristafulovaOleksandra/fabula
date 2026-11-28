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
    imperative: bool = False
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


def sentence_tags(sentence: Sentence, use_gold_imperative: bool = False) -> set[str]:
    tags: set[str] = set()
    imperative_words = [word for word in sentence.words if is_imperative_shape(word, sentence)]
    for word in sentence.words:
        if is_predicate(word) and word not in imperative_words:
            tags |= chain_tags(word)
        if word.deprel == "acl:relcl":
            tags.add("relative_clauses")
        if word.deprel == "expl" and word.lower == "there":
            tags.add("there_is")
        if base_deprel(word) == "advcl" and any(child.deprel == "mark" and child.lower in CONDITION_MARKERS for child in word.children):
            tags.add("conditionals")
    if comparison_words(sentence):
        tags.add("comparison")
    if "?" in sentence.text:
        tags.add("questions")
    if use_gold_imperative and sentence.gold_imperative is not None:
        imperative = sentence.gold_imperative
    else:
        imperative = bool(imperative_words)
    if imperative:
        tags.add("imperative")
    return tags


def tag_vector(tags: set[str]) -> list[int]:
    return [int(tag in tags) for tag in GRAMMAR_TAGS]
