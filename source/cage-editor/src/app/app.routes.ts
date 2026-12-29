import { Routes } from '@angular/router';
import { Home } from './home/home';
import { CreateOrganization } from './organizations/create-organization';
import { EditOrganization } from './organizations/edit-organization';
import { CreateTitle } from './titles/create-title';
import { EditTitle } from './titles/edit-title';
import { CreateTitleVersion } from './titles/create-title-version';
import { EditTitleVersion } from './titles/edit-title-version';
import { Attributes } from './attributes/attributes';
import { CreateAttribute } from './attributes/create-attribute';
import { EditAttribute } from './attributes/edit-attribute';
import { Tags } from './tags/tags';
import { CreateTag } from './tags/create-tag';
import { EditTag } from './tags/edit-tag';
import { CardTypes } from './card-types/card-types';
import { CreateCardType } from './card-types/create-card-type';
import { EditCardType } from './card-types/edit-card-type';
import { CardSets } from './card-sets/card-sets';
import { CreateCardSet } from './card-sets/create-card-set';
import { EditCardSet } from './card-sets/edit-card-set';
import { Cards } from './cards/cards';
import { CreateCard } from './cards/create-card';
import { Titles } from './titles/titles';
import { TitleVersions } from './titles/title-versions';
import { TitleVersionOverview } from './titles/title-version-overview';
import { Organizations } from './organizations/organizations';
import { PrivacyPolicy } from './privacy-policy/privacy-policy';
import { Usages } from './usages/usages';
import { GameModes } from './game-modes/game-modes';
import { GameModeForm } from './game-modes/game-mode-form';
import { GameModeTriggers } from './game-modes/game-mode-triggers';
import { GameLevels } from './game-levels/game-levels';
import { GameLevelForm } from './game-levels/game-level-form';
import { DeckLists } from './deck-lists/deck-lists';
import { DeckListForm } from './deck-lists/deck-list-form';
import { TestMatch } from './test-match/test-match';
import { MatchHistory } from './match-history/match-history';
import { MatchDetails } from './match-history/match-details';

export const routes: Routes = [
  { path: 'privacy-policy', component: PrivacyPolicy },
  {
    path: '',
    component: Home,
    children: [
      { path: '', component: Organizations },
      { path: 'organizations/new', component: CreateOrganization },
      { path: 'organizations/:organizationId/edit', component: EditOrganization },
      { path: 'organizations/:organizationId/titles', component: Titles },
      { path: 'organizations/:organizationId/titles/new', component: CreateTitle },
      { path: 'organizations/:organizationId/titles/:titleId/edit', component: EditTitle },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/new',
        component: CreateTitleVersion,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/edit',
        component: EditTitleVersion,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/deck-lists',
        component: DeckLists,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/deck-lists/new',
        component: DeckListForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/deck-lists/:deckListId/edit',
        component: DeckListForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId',
        component: TitleVersionOverview,
      },
      { path: 'organizations/:organizationId/titles/:titleId/versions', component: TitleVersions },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/test-match',
        component: TestMatch,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/match-history',
        component: MatchHistory,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/match-history/:matchId',
        component: MatchDetails,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-modes',
        component: GameModes,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-modes/new',
        component: GameModeForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-modes/:gameModeId/edit',
        component: GameModeForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-modes/:gameModeId/triggers',
        component: GameModeTriggers,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-levels',
        component: GameLevels,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-levels/new',
        component: GameLevelForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/game-levels/:gameLevelId/edit',
        component: GameLevelForm,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/attributes',
        component: Attributes,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/attributes/new',
        component: CreateAttribute,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/attributes/:attributeId/edit',
        component: EditAttribute,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/attributes/:attributeId/usages',
        component: Usages,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/tags',
        component: Tags,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/tags/new',
        component: CreateTag,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/tags/:tagId/edit',
        component: EditTag,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/tags/:tagId/usages',
        component: Usages,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets',
        component: CardSets,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/new',
        component: CreateCardSet,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/:cardSetId/edit',
        component: EditCardSet,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/:cardSetId/cards',
        component: Cards,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/:cardSetId/cards/new',
        component: CreateCard,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/:cardSetId/cards/:cardId/edit',
        redirectTo:
          '/organizations/:organizationId/titles/:titleId/versions/:versionId/card-sets/:cardSetId/cards',
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-types',
        component: CardTypes,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-types/new',
        component: CreateCardType,
      },
      {
        path: 'organizations/:organizationId/titles/:titleId/versions/:versionId/card-types/:cardTypeId/edit',
        component: EditCardType,
      },
    ],
  },
];
