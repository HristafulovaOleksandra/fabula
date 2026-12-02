export type UserRole = 'Student' | 'Author' | 'Admin'
export type CefrLevel = 'A1' | 'A2' | 'B1' | 'B2' | 'C'
export type NameVisibility = 'Private' | 'Teachers' | 'Public'
export type StoryStatus = 'Draft' | 'PendingModeration' | 'Published' | 'Blocked'
export type CharacterPosition = 'Left' | 'Right'

export interface User {
  id: string
  email: string
  username: string
  displayName: string
  nameVisibility: NameVisibility
  role: UserRole
  isTeacher: boolean
  level: CefrLevel | null
  favoriteTopics: string[]
  crystalBalance: number
  avatar: AvatarImage
  birthDate: string | null
}

export interface AuthResponse {
  token: string
  user: User
}

export interface Tag {
  id: number
  name: string
  kind: 'Genre' | 'Topic' | 'Grammar'
  status: 'Pending' | 'Approved' | 'Rejected' | 'Appealed'
  code?: string | null
}

export interface StorySummary {
  id: string
  title: string
  description: string
  coverImagePath: string | null
  coverFocusX: number
  coverFocusY: number
  coverZoom: number
  level: CefrLevel
  priceCrystals: number
  status: StoryStatus
  authorUsername: string
  authorDisplayName: string | null
  tags: Tag[]
  sceneCount: number
  updatedAt: string
  rating: number | null
  ratingCount: number
  ageRating: AgeRating
  visibility: StoryVisibility
}

export type AgeRating = 'All' | 'Teen' | 'Mature'

export type StoryVisibility = 'Public' | 'Private'

export interface StoryWord {
  word: string
  translation: string
}

export type Emotion = 'neutral' | 'happy' | 'sad' | 'surprised'

export interface Character {
  position: CharacterPosition
  storyCharacterId: string
  name: string | null
  imagePath: string | null
  emotion: string | null
  x: number
  y: number
  scale: number
  flip: boolean
}

export interface CharacterState {
  id: string | null
  key: string
  imagePath: string | null
}

export interface StoryCharacter {
  id: string
  name: string
  states: CharacterState[]
  voice: string
}

export interface Background {
  id: string
  name: string
  imagePath: string
  isLibrary: boolean
  category: string | null
}

export interface LibraryCharacter {
  id: string
  name: string
  category: string
  states: CharacterState[]
}

export interface LibraryBackgroundAdmin {
  id: string
  name: string
  imagePath: string
  category: string
  usedInScenes: number
}

export interface LibraryCharacterAdmin {
  id: string
  name: string
  category: string
  states: CharacterState[]
  usedInStories: number
}

export interface LibraryAdmin {
  backgrounds: LibraryBackgroundAdmin[]
  characters: LibraryCharacterAdmin[]
  categories: string[]
}

export interface Line {
  id: string | null
  speaker: string | null
  text: string
  level: CefrLevel | null
  levelScore: number | null
  levelChecked: boolean
  grammarTags?: string[]
  kind?: LineKind
  ruleTitle?: string | null
  ruleExample?: string | null
  ruleCode?: string | null
  ruleTitleUk?: string | null
  ruleTextUk?: string | null
}

export type LineKind = 'Speech' | 'Rule'

export interface UserRule {
  id: string
  code: string | null
  title: string
  text: string
  example: string
  titleUk: string | null
  textUk: string | null
  storyTitle: string | null
  savedAt: string
}

export interface Choice {
  id: string | null
  text: string
  nextSceneId: string | null
  priceCrystals: number
  isWrong?: boolean
}

export interface Scene {
  id: string
  title: string
  order: number
  backgroundId: string | null
  backgroundImagePath: string | null
  characters: Character[]
  lines: Line[]
  choices: Choice[]
  backgroundFocusX: number
  backgroundFocusY: number
  backgroundZoom: number
}

export interface StoryDetail {
  id: string
  authorId: string
  title: string
  description: string
  coverImagePath: string | null
  coverFocusX: number
  coverFocusY: number
  coverZoom: number
  level: CefrLevel
  priceCrystals: number
  status: StoryStatus
  startSceneId: string | null
  tags: Tag[]
  words: StoryWord[]
  allowedWords: string[]
  characters: StoryCharacter[]
  scenes: Scene[]
  authorUsername: string
  rating: number | null
  ratingCount: number
  ageRating: AgeRating
  visibility: StoryVisibility
  moderationNote: string
  narratorVoice: string
}

export interface PlaySession {
  sessionId: string
  storyId: string
  currentSceneId: string | null
  free: boolean
  purchasedChoiceIds: string[]
}

export interface ChoiceResult {
  nextSceneId: string | null
  finished: boolean
  spent: number
  balance: number
}

export type TransactionReason =
  | 'StoryCompleted'
  | 'DailyGoal'
  | 'StreakBonus'
  | 'PaidChoice'
  | 'PaidStory'
  | 'StreakFreeze'
  | 'WelcomeBonus'
  | 'AdminAdjustment'
  | 'WeeklyGoal'
  | 'QuizHint'
  | 'StorySale'
  | 'NewReader'
  | 'Promotion'

export interface Reward {
  reason: TransactionReason
  amount: number
}

export interface StreakInfo {
  current: number
  longest: number
  playedToday: boolean
  rescueDays: number
  rescuePrice: number
}

export type StreakDayState = 'Done' | 'Rescued' | 'Missed' | 'Today' | 'Future'

export interface StreakDay {
  date: string
  state: StreakDayState
  isToday: boolean
}

export interface Wallet {
  balance: number
  streak: StreakInfo
  dailyGoalReward: number
  week: StreakDay[]
  weeklyGoal: WeeklyGoal
  dailyGoalQuizAnswers: number
  quizAnswersToday: number
}

export interface WeeklyGoal {
  done: number
  target: number
  reward: number
  rewarded: boolean
}

export interface QuizHint {
  removed: string[]
  price: number
  balance: number
}

export interface MyPromotions {
  price: number
  days: number
  freeSlots: number
  nextSlotAt: string | null
  balance: number
  active: { storyId: string; endsAt: string }[]
}

export interface PromotionStatus {
  active: boolean
  endsAt: string | null
  price: number
  days: number
  freeSlots: number
  nextSlotAt: string | null
  balance: number
  blocker: string | null
}

export interface RecentStory {
  story: StorySummary
  lastPlayedAt: string
  completed: boolean
}

export interface WalletTransaction {
  id: string
  amount: number
  reason: TransactionReason
  storyTitle: string | null
  createdAt: string
}

export interface StoryAccess {
  price: number
  owned: boolean
  free: boolean
  completed: boolean
  reward: number
  balance: number
  canRate: boolean
  myRating: number | null
  assignment: AssignmentInfo | null
}

export interface PlaySummary {
  scenesVisited: number
  choicesMade: number
  wordsSaved: StoryWord[]
  crystalsEarned: number
  minutes: number
  completed: boolean
  free: boolean
  rewards: Reward[]
  balance: number
  streak: StreakInfo
  canRate: boolean
  myRating: number | null
}

export interface Economy {
  choicePriceMin: number
  choicePriceMax: number
  storyPriceMin: number
  storyPriceMax: number
}

export interface AnalyzedWord {
  text: string
  start: number
  end: number
  lemma: string
  level: CefrLevel | null
  aboveTarget: boolean
  rare: boolean
  simpler: string[]
  phrase?: boolean
}

export interface AnalyzedSentence {
  start: number
  end: number
  level: CefrLevel
  score: number
}

export interface LineAnalysis {
  moderation: TextModeration | null
  level: CefrLevel | null
  score: number | null
  confidence: number | null
  scale: 'dialogue' | 'narration'
  tooShort: boolean
  sentences: AnalyzedSentence[]
  words: AnalyzedWord[]
  grammar?: GrammarHit[]
  ignoredWords?: string[]
}

export interface GrammarHit {
  tag: string
  probability: number
  spans: { start: number; end: number }[]
  uncertain: boolean
  hasExample: boolean
}

export interface GrammarInfo {
  model: string
  tags: string[]
  baseRates: Record<string, number>
}

export interface PublicUser {
  id: string
  username: string
  displayName: string | null
  isTeacher: boolean
  avatar: AvatarImage | null
}

export interface AvatarImage {
  path: string | null
  focusX: number
  focusY: number
  zoom: number
}

export interface TeachingLink {
  id: string
  teacher: PublicUser
  student: PublicUser
  status: 'Pending' | 'Accepted'
  createdAt: string
  acceptedAt: string | null
}

export interface StudioStory {
  story: StorySummary
  totalLines: number
  uncheckedLines: number
  hardLines: number
}

export interface StudioOverview {
  recentStories: StudioStory[]
  storyCount: number
  publishedCount: number
  draftCount: number
  studentCount: number
  pendingInvitationCount: number
  followerCount: number
}

export interface ForYouStory {
  story: StorySummary
  reasons: string[]
}

export interface ForYou {
  level: CefrLevel | null
  levelFromTest: boolean
  stories: ForYouStory[]
}

export interface CountItem {
  name: string
  count: number
}

export interface AuthorStats {
  storyCount: number
  readerCount: number
  rating: number | null
  ratingCount: number
  levels: CountItem[]
  genres: CountItem[]
}

export interface AuthorProfile {
  author: PublicUser
  followerCount: number
  isFollowedByMe: boolean
  stories: StorySummary[]
  stats: AuthorStats
}

export interface StoryRatingResult {
  stars: number
  rating: number | null
  ratingCount: number
}

export interface PlacementQuestion {
  id: number
  instruction: string
  text: string
  options: { id: number; text: string }[]
}

export interface PlacementTest {
  questions: PlacementQuestion[]
  minTopics: number
  maxTopics: number
}

export interface PlacementLevelScore {
  level: CefrLevel
  correct: number
  total: number
}

export interface PlacementResult {
  level: CefrLevel
  previousLevel: CefrLevel | null
  levels: PlacementLevelScore[]
  user: User
}

export interface PlacementHistoryItem {
  level: CefrLevel
  previousLevel: CefrLevel | null
  correct: number
  total: number
  storiesBefore: number
  takenAt: string
}

export interface PlacementStatus {
  level: CefrLevel | null
  testedAt: string | null
  storiesSince: number
  retestAfter: number
  due: boolean
  history: PlacementHistoryItem[]
}

export type AssignmentState = 'Open' | 'Overdue' | 'Done'

export interface Assignment {
  id: string
  teacher: PublicUser
  student: PublicUser
  story: StorySummary
  dueDate: string | null
  note: string
  createdAt: string
  completedAt: string | null
  state: AssignmentState
}

export interface AssignmentInfo {
  teacher: string
  dueDate: string | null
  note: string
  done: boolean
}

export interface UserWord {
  id: string
  word: string
  translation: string
  storyTitle: string | null
  timesTapped: number
  attempts: number
  correct: number
  correctInRow: number
  learned: boolean
  markedKnown: boolean
  firstSeenAt: string
  lastSeenAt: string
}

export type QuizDirection = 'EnglishToUkrainian' | 'UkrainianToEnglish'

export interface QuizQuestion {
  wordId: string
  direction: QuizDirection
  prompt: string
  options: string[]
}

export interface QuizAnswer {
  correct: boolean
  correctAnswer: string
  correctInRow: number
  learned: boolean
  rewards: Reward[]
  balance: number | null
}

export type ModerationKind = 'mild' | 'strong' | 'sexual' | 'hate'

export interface FlaggedWord {
  text: string
  start: number
  end: number
  kind: ModerationKind
}

export interface TextModeration {
  age: '6+' | '12+' | '16+'
  verdict: 'ok' | 'review' | 'blocked'
  reasons: string[]
  words: FlaggedWord[]
}

export type ModerationVerdict = 'Ok' | 'Review' | 'Blocked'

export interface ModerationFinding {
  kind: 'text' | 'image'
  location: string
  sceneId: string | null
  text: string | null
  imagePath: string | null
  age: AgeRating
  verdict: ModerationVerdict
  reasons: string[]
  words: FlaggedWord[]
  modelAge: AgeRating
  modelVerdict: ModerationVerdict
  decided: boolean
}

export interface ModerationReport {
  available: boolean
  age: AgeRating
  verdict: ModerationVerdict
  findings: ModerationFinding[]
}

export interface QueueStory {
  id: string
  title: string
  authorUsername: string
  status: StoryStatus
  ageRating: AgeRating
  visibility: StoryVisibility
}

export interface QueueTag {
  id: number
  name: string
  kind: Tag['kind']
  status: Tag['status']
  creatorUsername: string | null
}

export interface QueueItem {
  id: string
  targetType: 'Story' | 'Line' | 'Image' | 'Tag'
  status: 'Pending' | 'Approved' | 'Rejected' | 'Appealed'
  reason: string
  authorMessage: string
  resolutionNote: string
  createdAt: string
  reviewedAt: string | null
  reviewedBy: string | null
  story: QueueStory | null
  tag: QueueTag | null
}

export interface AdminUser {
  id: string
  username: string
  email: string
  role: UserRole
  isBlocked: boolean
  isTeacher: boolean
  storyCount: number
  createdAt: string
  avatar: AvatarImage
  trust: AuthorTrust | null
}

export type TrustLevel = 'Normal' | 'Trusted' | 'Warning' | 'Danger'

export interface AuthorTrust {
  level: TrustLevel
  published: number
  flags: number
  rejected: number
  blocked: number
}

export interface ContentDecisionInput {
  content: string
  age: AgeRating
  blocked: boolean
}

export interface LevelPairCount {
  model: CefrLevel | null
  correct: CefrLevel
  count: number
}

export interface MlTraining {
  feedback: {
    labeled: number
    goal: number
    exact: number
    withinOne: number
    modelHigher: number
    modelLower: number
    pairs: LevelPairCount[]
  }
  moderation: {
    decisions: number
    kept: number
    lowered: number
    raised: number
    blocked: number
    reasons: { reason: string; decisions: number; lowered: number; kept: number; raised: number; blocked: number }[]
  }
  allowedWords: { word: string; stories: number }[]
  weeks: { week: string; checked: number; above: number; meanScore: number | null }[]
  reviewCandidates: number
}

export interface ReviewLine {
  id: string
  storyId: string
  storyTitle: string
  storyLevel: CefrLevel
  sceneTitle: string
  speaker: string
  text: string
  level: CefrLevel | null
  score: number | null
  margin: number
  correctLevel: CefrLevel | null
}

export interface NamedCount {
  name: string
  count: number
}

export interface StoryMlRow {
  id: string
  title: string
  authorUsername: string
  level: CefrLevel
  status: StoryStatus
  ageRating: AgeRating
  totalLines: number
  ratedLines: number
  shortLines: number
  aboveLevel: number
  grammarTags: string[]
  grammarLines: number
}

export interface GrammarStat {
  code: string
  name: string
  lines: number
  stories: number
  baseRate: number | null
}

export interface MlStats {
  modelName: string | null
  totalLines: number
  ratedLines: number
  shortLines: number
  uncheckedLines: number
  levels: NamedCount[]
  checkedPerDay: NamedCount[]
  storyAges: NamedCount[]
  storyStatuses: NamedCount[]
  imageVerdicts: NamedCount[]
  adminApproved: number
  adminRejected: number
  autoResolved: number
  openItems: number
  grammarModelName: string | null
  grammarCheckedLines: number
  linesWithGrammar: number
  grammar: GrammarStat[]
  stories: StoryMlRow[]
}

export interface LineMl {
  id: string
  sceneTitle: string
  sceneOrder: number
  order: number
  speaker: string
  text: string
  level: CefrLevel | null
  score: number | null
  checkedAt: string | null
  grammarTags: string[]
  correctLevel: CefrLevel | null
}

export interface StoryMlDetail {
  story: StoryMlRow
  lines: LineMl[]
}

export interface PopularStory {
  story: StorySummary
  readers: number
}

export interface AdminOverview {
  users: number
  students: number
  authors: number
  admins: number
  newUsersWeek: number
  blockedUsers: number
  publishedStories: number
  draftStories: number
  finishedWeek: number
  finishedTotal: number
  openQueue: number
  popular: PopularStory[]
}

export interface ReportSession {
  startedAt: string
  finishedAt: string
  seconds: number
  scenes: string[]
  choices: string[]
  ending: string | null
  understanding: number
  mistakes: ChoiceMistake[]
}

export interface ChoiceMistake {
  sceneId: string
  sceneTitle: string
  speaker: string | null
  prompt: string | null
  chosen: string
  correct: string[]
}

export type StatsPeriod = 'Month' | 'All'

export interface StoryStats {
  storyId: string
  title: string
  level: CefrLevel
  finishedAt: string
  seconds: number
  newWords: number
  learnedWords: number
  understandingCorrect: number
  understandingTotal: number
  hard: boolean
}

export interface StudentStats {
  username: string
  period: StatsPeriod
  from: string | null
  storiesCompleted: number
  attempts: number
  averageSeconds: number | null
  understandingCorrect: number
  understandingTotal: number
  wordsAdded: number
  wordsLearned: number
  wordsInDictionary: number
  quizAnswers: number
  quizCorrect: number
  activeDays: number
  currentStreak: number
  longestStreak: number
  hardWordsThreshold: number
  stories: StoryStats[]
}

export type NotificationKind = 'AssignmentGiven' | 'AssignmentCompleted' | 'Invitation' | 'InvitationAccepted' | 'LevelCheck'

export interface AppNotification {
  id: string
  kind: NotificationKind
  text: string
  link: string | null
  createdAt: string
  read: boolean
}

export interface NotificationList {
  unread: number
  items: AppNotification[]
}

export interface ReportWord {
  word: string
  translation: string
  isTarget: boolean
  timesTapped: number
  quizSeen: number
  quizCorrect: number
  learned: boolean
  addedAt: string
}

export interface AssignmentReport {
  id: string
  storyId: string
  storyTitle: string
  studentUsername: string
  assignedAt: string
  dueDate: string | null
  completedAt: string | null
  attempts: number
  finishedAttempts: number
  session: ReportSession | null
  targetWordCount: number
  targetWordsAdded: number
  words: ReportWord[]
}
