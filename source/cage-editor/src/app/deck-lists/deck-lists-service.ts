import { HttpClient } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CardSetsService } from '../card-sets/card-sets-service';
import { CardTypesService } from '../card-types/card-types-service';
import { CardsService } from '../cards/cards-service';
import { DeckListCardOptionDto, DeckListDto } from './deck-lists-model';

export const maximumDeckLists = 100;
export const maximumCardsPerDeckList = 1000;
export const maximumDeckListCardCount = 2147483647;

@Service()
export class DeckListsService {
  private readonly http = inject(HttpClient);
  private readonly cardSetsService = inject(CardSetsService);
  private readonly cardTypesService = inject(CardTypesService);
  private readonly cardsService = inject(CardsService);
  private readonly deckListsByVersion = signal<Record<string, DeckListDto[]>>({});
  private readonly pendingRequests = new Map<string, Promise<DeckListDto[]>>();
  private readonly pendingRequestTokens = new Map<string, object>();
  private readonly generationsByVersion = new Map<string, number>();

  getDeckLists(titleId: string, versionId: string): DeckListDto[] {
    return this.deckListsByVersion()[this.cacheKey(titleId, versionId)] ?? [];
  }

  hasDeckLists(titleId: string, versionId: string): boolean {
    return Object.prototype.hasOwnProperty.call(
      this.deckListsByVersion(),
      this.cacheKey(titleId, versionId),
    );
  }

  loadDeckLists(
    organizationId: string,
    titleId: string,
    versionId: string,
  ): Promise<DeckListDto[]> {
    const cacheKey = this.cacheKey(titleId, versionId);
    if (this.hasDeckLists(titleId, versionId)) {
      return Promise.resolve(this.getDeckLists(titleId, versionId));
    }

    const pendingRequest = this.pendingRequests.get(cacheKey);
    if (pendingRequest) {
      return pendingRequest;
    }

    const generation = this.generationsByVersion.get(cacheKey) ?? 0;
    const requestToken = {};
    const request = firstValueFrom(
      this.http.get<DeckListDto[]>(
        `/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/deck-lists`,
      ),
    )
      .then((deckLists) => {
        if ((this.generationsByVersion.get(cacheKey) ?? 0) === generation) {
          this.setDeckLists(titleId, versionId, deckLists ?? []);
        }
        return this.getDeckLists(titleId, versionId);
      })
      .finally(() => {
        if (this.pendingRequestTokens.get(cacheKey) === requestToken) {
          this.pendingRequests.delete(cacheKey);
          this.pendingRequestTokens.delete(cacheKey);
        }
      });
    this.pendingRequests.set(cacheKey, request);
    this.pendingRequestTokens.set(cacheKey, requestToken);
    return request;
  }

  async loadCardOptions(
    organizationId: string,
    titleId: string,
    versionId: string,
  ): Promise<DeckListCardOptionDto[]> {
    const [cardSets, cardTypes] = await Promise.all([
      this.cardSetsService.loadCardSets(organizationId, titleId, versionId),
      this.cardTypesService.loadCardTypes(organizationId, titleId, versionId),
    ]);
    const cardTypeNames = new Map(cardTypes.map((cardType) => [cardType.id, cardType.name]));
    const cardsBySet = await Promise.all(
      cardSets.map(async (cardSet) => ({
        cardSet,
        cards: await this.cardsService.loadCards(organizationId, titleId, versionId, cardSet.id),
      })),
    );
    return cardsBySet.flatMap(({ cardSet, cards }) =>
      cards.map((card) => ({
        id: card.id,
        name: card.name,
        cardSetName: cardSet.name,
        cardTypeId: card.cardTypeId,
        cardTypeName: cardTypeNames.get(card.cardTypeId) ?? 'Unavailable card type',
      })),
    );
  }

  setDeckLists(titleId: string, versionId: string, deckLists: DeckListDto[]): void {
    this.deckListsByVersion.update((deckListsByVersion) => ({
      ...deckListsByVersion,
      [this.cacheKey(titleId, versionId)]: [...deckLists].sort((a, b) =>
        a.name.localeCompare(b.name),
      ),
    }));
  }

  invalidateDeckListsForVersion(titleId: string, versionId: string): void {
    const cacheKey = this.cacheKey(titleId, versionId);
    this.generationsByVersion.set(cacheKey, (this.generationsByVersion.get(cacheKey) ?? 0) + 1);
    this.deckListsByVersion.update((deckListsByVersion) => {
      const updated = { ...deckListsByVersion };
      delete updated[cacheKey];
      return updated;
    });
    this.pendingRequests.delete(cacheKey);
    this.pendingRequestTokens.delete(cacheKey);
  }

  private cacheKey(titleId: string, versionId: string): string {
    return `${titleId}:${versionId}`;
  }
}
