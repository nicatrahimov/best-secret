import { Category, imagePath } from '../../../core/storefront-api';

export const categoryThumbnail = (category: Category) =>
  category.imageKey ? imagePath(category.imageKey, 400) : null;
