import type { SaveRecipeRequest } from './save-recipe-request';

/** The source of a recipe is fixed once it is saved. */
export type UpdateRecipeRequest = Omit<SaveRecipeRequest, 'sourceUrl'>;
