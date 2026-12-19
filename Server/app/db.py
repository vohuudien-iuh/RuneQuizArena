"""Kết nối cơ sở dữ liệu.

- Ở máy (mặc định): SQLite, một file trong thư mục data/.
- Trên cloud: đặt biến môi trường DATABASE_URL (Postgres bất kỳ, nếu muốn giữ dữ liệu lâu), code giữ nguyên.
"""
import os

from sqlalchemy import (BigInteger, Boolean, Column, Float, ForeignKey, Integer, String, Text,
                        create_engine)
from sqlalchemy.orm import DeclarativeBase, relationship, sessionmaker


def _database_url() -> str:
    url = os.environ.get("DATABASE_URL", "").strip()
    if not url:
        os.makedirs(os.environ.get("DATA_DIR", "data"), exist_ok=True)
        return "sqlite:///" + os.path.join(os.environ.get("DATA_DIR", "data"), "rune_math_mage.db")
    # Render / Heroku cho dạng postgres://..., SQLAlchemy cần tên driver
    if url.startswith("postgres://"):
        url = "postgresql+psycopg://" + url[len("postgres://"):]
    elif url.startswith("postgresql://"):
        url = "postgresql+psycopg://" + url[len("postgresql://"):]
    return url


DATABASE_URL = _database_url()
IS_SQLITE = DATABASE_URL.startswith("sqlite")
engine = create_engine(
    DATABASE_URL,
    connect_args={"check_same_thread": False} if IS_SQLITE else {},
    pool_pre_ping=True,      # Postgres trên cloud hay ngắt kết nối rảnh → kiểm tra trước khi dùng
    pool_recycle=300,
)
SessionLocal = sessionmaker(bind=engine, expire_on_commit=False)


class Base(DeclarativeBase):
    pass


class Room(Base):
    """Một phòng học: gắn với một bộ câu hỏi và một mã 6 số."""
    __tablename__ = "rooms"

    id = Column(String(32), primary_key=True)
    code = Column(String(6), unique=True, index=True, nullable=False)
    owner_key = Column(String(64), index=True, nullable=False)   # khoá bí mật của máy giáo viên
    title = Column(String(80), nullable=False)
    teacher = Column(String(60), nullable=False)
    kind = Column(Integer, nullable=False)          # 0 = trực tiếp, 1 = giao bài
    state = Column(Integer, nullable=False)         # 0 chờ, 1 đang chơi/đang mở, 2 xong ván, 3 đã đóng
    boss_count = Column(Integer, nullable=False, default=3)
    question_goal = Column(Integer, nullable=False, default=10)
    round = Column(Integer, nullable=False, default=1)
    attempt_limit = Column(Integer, nullable=False, default=1)
    created_ms = Column(BigInteger, nullable=False)
    closes_at_ms = Column(BigInteger, nullable=False, default=0)
    closed_ms = Column(BigInteger, nullable=False, default=0)
    last_active_ms = Column(BigInteger, nullable=False)
    started_ms = Column(BigInteger, nullable=False, default=0)       # lúc bấm Bắt đầu (trực tiếp)
    question_count = Column(Integer, nullable=False, default=0)
    set_json = Column(Text, nullable=False)                     # bộ câu hỏi (JSON của Unity)
    q_asked_json = Column(Text, nullable=False, default="[]")   # thống kê từng câu
    q_wrong_json = Column(Text, nullable=False, default="[]")

    players = relationship("Player", back_populates="room", cascade="all, delete-orphan",
                           order_by="Player.joined_ms")


class Player(Base):
    """Một học sinh trong phòng."""
    __tablename__ = "players"

    id = Column(String(16), primary_key=True)
    room_id = Column(String(32), ForeignKey("rooms.id", ondelete="CASCADE"), index=True, nullable=False)
    token = Column(String(64), unique=True, index=True, nullable=False)   # khoá bí mật của máy học sinh
    name = Column(String(40), nullable=False)
    status = Column(Integer, nullable=False, default=0)   # 0 chờ, 1 đang chơi, 2 xong, 3 đã rời
    score = Column(Integer, nullable=False, default=0)
    bosses_defeated = Column(Integer, nullable=False, default=0)
    answered = Column(Integer, nullable=False, default=0)
    correct = Column(Integer, nullable=False, default=0)
    victory = Column(Boolean, nullable=False, default=False)
    seconds = Column(Float, nullable=False, default=0.0)
    attempts = Column(Integer, nullable=False, default=0)
    mistakes_json = Column(Text, nullable=False, default="[]")
    best_json = Column(Text, nullable=False, default="")    # giao bài: kết quả tốt nhất trước lượt đang làm
    joined_ms = Column(BigInteger, nullable=False)
    attempt_started_ms = Column(BigInteger, nullable=False, default=0)
    last_seen_ms = Column(BigInteger, nullable=False, default=0)

    room = relationship("Room", back_populates="players")


class Account(Base):
    """Tài khoản người chơi. Mọi tài khoản như nhau: ai cũng tạo phòng, vào phòng, soạn đề được."""
    __tablename__ = "accounts"

    id = Column(String(16), primary_key=True)
    username = Column(String(24), unique=True, index=True, nullable=False)   # chữ thường, không dấu
    display_name = Column(String(40), nullable=False)
    pw_salt = Column(String(32), nullable=False)
    pw_hash = Column(String(128), nullable=False)          # scrypt, không lưu mật khẩu gốc
    owner_key = Column(String(64), unique=True, index=True, nullable=False)   # khoá chủ phòng của tài khoản (= X-Teacher-Key)
    stars = Column(Integer, nullable=False, default=0)
    character = Column(String(32), nullable=False, default="")
    created_ms = Column(BigInteger, nullable=False)
    last_login_ms = Column(BigInteger, nullable=False, default=0)

    sessions = relationship("AccountSession", back_populates="account", cascade="all, delete-orphan")


class AccountSession(Base):
    """Một lần đăng nhập trên một máy (game gửi mã này trong header X-Account-Token)."""
    __tablename__ = "account_sessions"

    token = Column(String(64), primary_key=True)
    account_id = Column(String(16), ForeignKey("accounts.id", ondelete="CASCADE"), index=True, nullable=False)
    created_ms = Column(BigInteger, nullable=False)
    last_ms = Column(BigInteger, nullable=False)

    account = relationship("Account", back_populates="sessions")


def init_db() -> None:
    Base.metadata.create_all(engine)
