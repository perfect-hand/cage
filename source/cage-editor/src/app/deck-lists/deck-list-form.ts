import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { form, FormField, maxLength, pattern, required } from '@angular/forms/signals';
import {
  MatAutocompleteModule,
  MatAutocompleteSelectedEvent,
} from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TitleVersionsService } from '../titles/title-versions-service';
import { ToastService } from '../toast-service';
import {
  DeckListCardDto,
  DeckListCardOptionDto,
  DeckListDto,
  DeckListRequestDto,
} from './deck-lists-model';
import {
  DeckListsService,
  maximumCardsPerDeckList,
  maximumDeckListCardCount,
  maximumDeckLists,
} from './deck-lists-service';

@Component({
  selector: 'deck-list-form',
  imports: [
    FormField,
    MatAutocompleteModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    RouterLink,
  ],
  templateUrl: './deck-list-form.html',
  styleUrl: './deck-list-form.scss',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class DeckListForm implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly deckListsService = inject(DeckListsService);
  private readonly versionsService = inject(TitleVersionsService);
  private readonly toastService = inject(ToastService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly deckListId = input<string>();
  readonly isEditing = computed(() => !!this.deckListId());
  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  readonly isReadOnly = signal(false);
  readonly atLimit = signal(false);
  readonly notFound = signal(false);
  readonly saveError = signal('');
  readonly availableCards = signal<DeckListCardOptionDto[]>([]);
  readonly cards = signal<DeckListCardDto[]>([]);
  readonly cardQuery = signal('');
  readonly model = signal({ name: '' });
  readonly deckListForm = form(this.model, (path) => {
    required(path.name, { message: 'Enter a deck list name.' });
    pattern(path.name, /\S/, { message: 'Enter a deck list name.' });
    maxLength(path.name, 50, { message: 'Enter a deck list name of at most 50 characters.' });
  });
  readonly availableCardOptions = computed(() => {
    const selectedIds = new Set(this.cards().map((card) => card.cardId));
    const query = this.cardQuery().trim().toLowerCase();
    return this.availableCards()
      .filter(
        (card) =>
          !selectedIds.has(card.id) &&
          `${card.name} ${card.cardSetName}`.toLowerCase().includes(query),
      )
      .sort((a, b) => a.name.localeCompare(b.name) || a.cardSetName.localeCompare(b.cardSetName));
  });
  readonly cardGroups = computed(() => {
    const options = new Map(this.availableCards().map((card) => [card.id, card]));
    const groups = new Map<
      string,
      {
        id: string;
        name: string;
        count: number;
        cards: (DeckListCardDto & { name: string; cardSetName: string })[];
      }
    >();
    for (const card of this.cards()) {
      const option = options.get(card.cardId);
      const id = option ? `type:${option.cardTypeId}` : 'unavailable';
      let group = groups.get(id);
      if (!group) {
        group = { id, name: option?.cardTypeName ?? 'Unavailable cards', count: 0, cards: [] };
        groups.set(id, group);
      }
      group.count += card.count;
      group.cards.push({
        ...card,
        name: option?.name ?? 'Unavailable card',
        cardSetName: option?.cardSetName ?? '',
      });
    }
    return [...groups.values()]
      .map((group) => ({
        ...group,
        cards: group.cards.sort(
          (a, b) => a.name.localeCompare(b.name) || a.cardSetName.localeCompare(b.cardSetName),
        ),
      }))
      .sort((a, b) => a.name.localeCompare(b.name));
  });
  readonly totalCardCount = computed(() =>
    this.cards().reduce((total, card) => total + card.count, 0),
  );
  readonly hasInvalidCounts = computed(() =>
    this.cards().some(
      (card) =>
        !Number.isInteger(card.count) || card.count < 1 || card.count > maximumDeckListCardCount,
    ),
  );
  readonly hasUnavailableCards = computed(() => {
    const availableCardIds = new Set(this.availableCards().map((card) => card.id));
    return this.cards().some((card) => !availableCardIds.has(card.cardId));
  });
  readonly maximumDeckLists = maximumDeckLists;
  readonly maximumCardsPerDeckList = maximumCardsPerDeckList;
  readonly maximumDeckListCardCount = maximumDeckListCardCount;

  ngOnInit(): void {
    void this.loadForm();
  }

  addCard(event: MatAutocompleteSelectedEvent, field: HTMLInputElement): void {
    const cardId = event.option.value as string;
    field.value = '';
    this.cardQuery.set('');
    if (
      !cardId ||
      this.isReadOnly() ||
      this.cards().length >= maximumCardsPerDeckList ||
      this.cards().some((card) => card.cardId === cardId) ||
      !this.availableCards().some((card) => card.id === cardId)
    ) {
      return;
    }

    this.cards.update((cards) => [...cards, { cardId, count: 1 }]);
  }

  setCardCount(cardId: string, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    const count = value ? Number(value) : 0;
    this.cards.update((cards) =>
      cards.map((card) => (card.cardId === cardId ? { ...card, count } : card)),
    );
  }

  removeCard(cardId: string): void {
    this.cards.update((cards) => cards.filter((card) => card.cardId !== cardId));
  }

  async saveDeckList(): Promise<void> {
    if (
      this.deckListForm().invalid() ||
      this.hasInvalidCounts() ||
      this.hasUnavailableCards() ||
      this.cards().length > maximumCardsPerDeckList ||
      this.isSubmitting() ||
      this.isReadOnly() ||
      this.atLimit()
    ) {
      return;
    }

    this.isSubmitting.set(true);
    this.saveError.set('');
    const versionId = this.versionId();
    const request: DeckListRequestDto = {
      name: this.model().name.trim(),
      cards: this.cards().map((card) => ({ ...card })),
    };
    try {
      const deckLists = await this.deckListsService.loadDeckLists(
        this.organizationId(),
        this.titleId(),
        versionId,
      );
      if (!this.isEditing() && deckLists.length >= maximumDeckLists) {
        this.atLimit.set(true);
        return;
      }

      if (this.deckListId()) {
        await firstValueFrom(
          this.http.put<void>(
            `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${versionId}/deck-lists/${this.deckListId()}`,
            request,
          ),
        );
        const updatedDeckList: DeckListDto = {
          id: this.deckListId()!,
          ...request,
          isValid: !this.hasUnavailableCards(),
        };
        this.deckListsService.setDeckLists(
          this.titleId(),
          versionId,
          deckLists.map((deckList) =>
            deckList.id === updatedDeckList.id ? updatedDeckList : deckList,
          ),
        );
      } else {
        const createdDeckList = await firstValueFrom(
          this.http.post<DeckListDto>(
            `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${versionId}/deck-lists`,
            request,
          ),
        );
        this.deckListsService.setDeckLists(this.titleId(), versionId, [
          ...deckLists,
          createdDeckList,
        ]);
      }

      await this.router.navigate(this.listRoute());
    } catch (error) {
      console.error('Failed to save deck list.', error);
      this.saveError.set(
        'Could not save the deck list. The version may have changed or the deck data may be too large. Check the cards and try again.',
      );
      if (!(error instanceof HttpErrorResponse)) {
        this.toastService.showError('Failed to save deck list.');
      }
    } finally {
      this.isSubmitting.set(false);
    }
  }

  private async loadForm(): Promise<void> {
    try {
      const [versions, availableCards, deckLists] = await Promise.all([
        this.versionsService.loadVersions(this.organizationId(), this.titleId()),
        this.deckListsService.loadCardOptions(
          this.organizationId(),
          this.titleId(),
          this.versionId(),
        ),
        this.deckListsService.loadDeckLists(
          this.organizationId(),
          this.titleId(),
          this.versionId(),
        ),
      ]);
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.isReadOnly.set(version.isReadOnly);
      this.atLimit.set(!this.isEditing() && deckLists.length >= maximumDeckLists);
      this.availableCards.set(availableCards);

      if (this.deckListId()) {
        const deckList = deckLists.find((item) => item.id === this.deckListId());
        if (!deckList) {
          this.notFound.set(true);
          return;
        }
        this.model.set({ name: deckList.name });
        this.cards.set(deckList.cards.map((card) => ({ ...card })));
      }
    } catch (error) {
      console.error('Failed to load deck list.', error);
      this.notFound.set(true);
    } finally {
      this.isLoading.set(false);
    }
  }

  listRoute(): (string | number)[] {
    return [
      '/organizations',
      this.organizationId(),
      'titles',
      this.titleId(),
      'versions',
      this.versionId(),
      'deck-lists',
    ];
  }
}
