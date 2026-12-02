export interface RuleTemplate {
  title: string
  text: string
  example: string
  titleUk: string
  textUk: string
}

export const RULE_TEMPLATES: Record<string, RuleTemplate> = {
  present_simple: {
    title: 'Present Simple: habits and facts',
    text: 'Use it for things that happen always, often or regularly, and for facts. Use the verb as it is, but add -s or -es after he / she / it. Use do / does for negatives and questions.',
    example: 'She works at the station. Do you live here?',
    titleUk: 'Present Simple – звичайні дії',
    textUk: 'Говоримо про те, що буває завжди, часто або регулярно, і про факти. Форма: дієслово без змін, але з he / she / it додаємо -s або -es. Заперечення і питання – з do / does.',
  },
  present_continuous: {
    title: 'Present Continuous: happening now',
    text: 'Use it for actions happening at this moment or for a short time. Form: am / is / are + verb with -ing.',
    example: 'I am looking for my ticket. They are waiting outside.',
    titleUk: 'Present Continuous – дія саме зараз',
    textUk: 'Дія відбувається в цей момент або тимчасово. Форма: am / is / are + дієслово з -ing.',
  },
  past_simple: {
    title: 'Past Simple: finished actions',
    text: 'Use it for finished actions in the past, often with yesterday, last week or ago. Regular verbs add -ed, irregular verbs have their own form (go → went). Use did for negatives and questions.',
    example: 'We missed the train yesterday. Did you see him?',
    titleUk: 'Past Simple – що сталося в минулому',
    textUk: 'Завершена дія в минулому, часто з yesterday, last week, ago. Правильні дієслова отримують -ed, неправильні мають власну форму (go → went). Заперечення і питання – з did.',
  },
  past_continuous: {
    title: 'Past Continuous: in progress in the past',
    text: 'Use it for an action that was in progress at a moment in the past, often interrupted by another action. Form: was / were + verb with -ing.',
    example: 'I was reading when the phone rang.',
    titleUk: 'Past Continuous – що тривало в минулому',
    textUk: 'Дія тривала в певний момент минулого, часто її перериває інша дія. Форма: was / were + дієслово з -ing.',
  },
  present_perfect: {
    title: 'Present Perfect: result now',
    text: 'Use it when something happened before, but the result matters now, or for life experience. Form: have / has + past participle (seen, lost, finished).',
    example: 'I have lost my key. Have you ever been to London?',
    titleUk: 'Present Perfect – результат на зараз',
    textUk: 'Дія сталася раніше, але важливий її результат зараз, або досвід «колись у житті». Форма: have / has + третя форма дієслова (seen, lost, finished).',
  },
  past_perfect: {
    title: 'Past Perfect: earlier in the past',
    text: 'Use it for an action that happened before another action in the past. Form: had + past participle.',
    example: 'When we arrived, the train had already left.',
    titleUk: 'Past Perfect – ще раніше в минулому',
    textUk: 'Дія сталася до іншої дії в минулому. Форма: had + третя форма дієслова.',
  },
  future_will: {
    title: 'Future with will',
    text: 'Use it for decisions made at the moment of speaking, promises and predictions. Form: will + verb; the negative is won’t.',
    example: 'I will help you. It will rain tomorrow.',
    titleUk: 'Майбутнє з will',
    textUk: 'Рішення в момент мовлення, обіцянка або прогноз. Форма: will + дієслово без змін; заперечення – won’t.',
  },
  going_to: {
    title: 'be going to: plans',
    text: 'Use it for plans you already have and for things that are about to happen because you can see the signs. Form: am / is / are + going to + verb.',
    example: 'We are going to visit grandma. Look, it is going to rain!',
    titleUk: 'be going to – план або очевидне майбутнє',
    textUk: 'Говоримо про намір, який уже є, або про те, що от-от станеться, бо є ознаки. Форма: am / is / are + going to + дієслово.',
  },
  modal_verbs: {
    title: 'Modal verbs',
    text: 'can – ability or possibility; must / have to – it is necessary; should – advice; may / might – maybe. After them, use the verb without to.',
    example: 'You should buy a ticket. I can’t find the platform.',
    titleUk: 'Модальні дієслова',
    textUk: 'can – вміти, могти; must / have to – треба; should – варто, порада; may / might – можливо. Після них дієслово без to і без змін.',
  },
  passive: {
    title: 'Passive voice',
    text: 'Use it when what happened to something is more important than who did it. Form: be in the right tense + past participle; add the doer with by.',
    example: 'The door was locked. The book is written by a famous author.',
    titleUk: 'Пасивний стан',
    textUk: 'Важливо, що сталося з предметом, а не хто це зробив. Форма: be у потрібному часі + третя форма дієслова; виконавця можна додати через by.',
  },
  conditionals: {
    title: 'Conditionals with if',
    text: 'The if part is the condition, the other part is the result. Real situation: if + Present Simple, will + verb. Imagined situation: if + Past Simple, would + verb.',
    example: 'If it rains, we will stay home. If I had a map, I would find the way.',
    titleUk: 'Умовні речення з if',
    textUk: 'Перша частина – умова (if …), друга – наслідок. Реальна умова: if + Present Simple, will + дієслово. Уявна: if + Past Simple, would + дієслово.',
  },
  comparison: {
    title: 'Comparatives and superlatives',
    text: 'Short adjectives: -er / the -est (cheap → cheaper → the cheapest). Long adjectives: more / the most (more expensive). Irregular: good → better → the best, bad → worse → the worst.',
    example: 'This train is faster than the bus. It is the best café in town.',
    titleUk: 'Порівняння прикметників',
    textUk: 'Короткі слова: -er / the -est (cheap → cheaper → the cheapest). Довгі слова: more / the most (more expensive). Винятки: good → better → the best, bad → worse → the worst.',
  },
  relative_clauses: {
    title: 'Relative clauses: who, which, that',
    text: 'They add information about a noun. who – for people, which – for things, that – for both, where – for places.',
    example: 'The man who helped me was very kind. This is the bag that I lost.',
    titleUk: 'Підрядні речення з who / which / that',
    textUk: 'Додають пояснення до іменника. who – про людей, which – про речі, that – про обох; where – про місце.',
  },
  imperative: {
    title: 'Imperative',
    text: 'Use it for requests, advice and orders. Start with the verb; the negative is don’t. Add please to be polite.',
    example: 'Wait here, please. Don’t touch that!',
    titleUk: 'Наказовий спосіб',
    textUk: 'Прохання, порада або наказ. Форма: дієслово без змін на початку речення; заперечення – don’t. Ввічливо – додати please.',
  },
  questions: {
    title: 'Questions',
    text: 'Put the helping verb before the subject: do / does / did, am / is / are, can, will. Question words (what, where, why…) go first.',
    example: 'Where is the exit? Can you help me?',
    titleUk: 'Питання',
    textUk: 'Допоміжне дієслово стоїть перед підметом: do / does / did, am / is / are, can, will. Питальне слово (what, where, why…) – на самому початку.',
  },
  there_is: {
    title: 'There is / there are',
    text: 'Use it to say that something exists or is somewhere. there is – for one thing, there are – for several things.',
    example: 'There is a café near the station. There are two trains today.',
    titleUk: 'There is / there are',
    textUk: 'Кажемо, що щось є або знаходиться десь. there is – для одного предмета, there are – для кількох.',
  },
}

export const emptyRule = (code: string | null) => {
  const template = code ? RULE_TEMPLATES[code] : undefined
  return {
    ruleCode: code,
    ruleTitle: template?.title ?? '',
    text: template?.text ?? '',
    ruleExample: template?.example ?? '',
    ruleTitleUk: template?.titleUk ?? '',
    ruleTextUk: template?.textUk ?? '',
  }
}
