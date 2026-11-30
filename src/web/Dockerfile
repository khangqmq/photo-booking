# Giai đoạn 1: Build Angular
FROM node:22 AS build

WORKDIR /app

# Cài dependencies
COPY package*.json ./

RUN npm ci

# Copy mã nguồn
COPY . .

# Build production
RUN npm run build


# Giai đoạn 2: Chạy bằng Nginx
FROM nginx:alpine

# Cấu hình Nginx
COPY nginx.conf /etc/nginx/conf.d/default.conf

# Copy kết quả build Angular
COPY --from=build /app/dist/web/browser /usr/share/nginx/html

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]